using System;

namespace ConvenienceOptimization
{
    // 记录游戏原始堆叠上限，并统一计算某个仓储组件的单格容量。
    // 建筑实体上的仓储（entityId > 0）始终使用原版容量；玩家背包、机甲等非建筑存储使用当前倍率。
    internal static class ItemStackMultiplierFeature
    {
        private const int MinStackSize = 1;
        private const int MaxStackSize = 1_000_000;
        internal const int MinMultiplier = 1;
        internal const int MaxMultiplier = 100;
        internal const int DefaultMultiplier = 10;

        // 与原版 StorageComponent.kMaxItemId 一致，按物品 ID 索引，不是实际物品数量。
        private const int MaxItemIdExclusive = 12_000;
        private static int[] _baseStackSizes;
        private static int _currentMultiplier = MinMultiplier;

        internal static bool HasBaseSizes => _baseStackSizes != null;

        internal static int ClampMultiplier(int multiplier)
        {
            return multiplier < MinMultiplier ? MinMultiplier
                : multiplier > MaxMultiplier ? MaxMultiplier : multiplier;
        }

        // 先用 long 计算再限制容量，避免大堆叠与倍率相乘时溢出。
        private static int ClampStackSize(long size)
        {
            return size < MinStackSize ? MinStackSize
                : size > MaxStackSize ? MaxStackSize : (int)size;
        }

        private static void CaptureBaseSizes(ItemProtoSet itemSet)
        {
            if (_baseStackSizes != null)
            {
                return;
            }

            int[] baseStackSizes = new int[MaxItemIdExclusive];
            foreach (ItemProto item in itemSet.dataArray)
            {
                if (item == null)
                {
                    continue;
                }

                int id = item.ID;
                if ((uint)id < (uint)baseStackSizes.Length)
                {
                    baseStackSizes[id] = ClampStackSize(item.StackSize);
                }
            }
            _baseStackSizes = baseStackSizes;
        }

        // 缓存和回退值均已限制在合法容量内，建筑不需要再乘 1 或二次限幅。
        internal static int GetBuildingBaseSize(int itemId)
        {
            if (_baseStackSizes != null && (uint)itemId < (uint)_baseStackSizes.Length)
            {
                int baseSize = _baseStackSizes[itemId];
                if (baseSize > 0)
                {
                    return baseSize;
                }
            }

            int[] stackCounts = StorageComponent.itemStackCount;
            if (stackCounts != null && (uint)itemId < (uint)stackCounts.Length)
            {
                return ClampStackSize(stackCounts[itemId]);
            }
            return MinStackSize;
        }

        private static int Scale(int baseSize, int multiplier)
        {
            return ClampStackSize((long)baseSize * multiplier);
        }

        internal static int GetCapacity(StorageComponent storage, int itemId)
        {
            int baseSize = GetBuildingBaseSize(itemId);
            return storage != null && storage.entityId > 0 ? baseSize : Scale(baseSize, _currentMultiplier);
        }

        internal static int Apply(ItemProtoSet itemSet, int multiplier)
        {
            if (itemSet == null || itemSet.dataArray == null)
            {
                return 0;
            }

            CaptureBaseSizes(itemSet);
            // 唯一写入点，保证仓储热点路径读取的倍率始终至少为 1。
            _currentMultiplier = Math.Max(MinMultiplier, multiplier);
            int[] stackCounts = StorageComponent.itemStackCount;
            int changedCount = 0;

            foreach (ItemProto item in itemSet.dataArray)
            {
                if (item == null)
                {
                    continue;
                }

                int id = item.ID;
                int newSize = Scale(GetBuildingBaseSize(id), _currentMultiplier);
                if (item.StackSize != newSize)
                {
                    item.StackSize = newSize;
                    changedCount++;
                }

                if (stackCounts != null && (uint)id < (uint)stackCounts.Length)
                {
                    stackCounts[id] = newSize;
                }
            }

            return changedCount;
        }

        internal static void RefreshStorage(StorageComponent storage, bool notify)
        {
            if (storage == null || storage.grids == null)
            {
                return;
            }

            int count = Math.Min(storage.size, storage.grids.Length);
            bool changed = false;
            for (int i = 0; i < count; i++)
            {
                int itemId = storage.grids[i].itemId;
                if (itemId <= 0)
                {
                    continue;
                }

                int capacity = GetCapacity(storage, itemId);
                if (storage.grids[i].stackSize != capacity)
                {
                    storage.grids[i].stackSize = capacity;
                    changed = true;
                }
            }

            if (changed && notify)
            {
                storage.NotifyStorageChange();
            }
        }

        private static void RefreshMechaStorages(Mecha mecha, bool notify)
        {
            if (mecha == null)
            {
                return;
            }

            // warpStorage 的单格容量是机甲曲速仓的固定值 20，不跟随倍率。
            RefreshStorage(mecha.reactorStorage, notify);
            RefreshStorage(mecha.ammoStorage, notify);
            RefreshStorage(mecha.bombStorage, notify);
            RefreshStorage(mecha.fighterStorage, notify);
        }

        internal static void RefreshPlayerStorages(Player player, bool notify)
        {
            if (player == null)
            {
                return;
            }

            RefreshStorage(player.package, notify);
            RefreshMechaStorages(player.mecha, notify);
            RefreshDeliveryPackage(player.deliveryPackage);
        }

        internal static void RefreshDeliveryPackage(DeliveryPackage deliveryPackage)
        {
            if (deliveryPackage == null || deliveryPackage.grids == null)
            {
                return;
            }

            int multiplier = _currentMultiplier;
            for (int i = 0; i < deliveryPackage.grids.Length; i++)
            {
                int itemId = deliveryPackage.grids[i].itemId;
                if (itemId <= 0)
                {
                    continue;
                }

                int capacity = Scale(GetBuildingBaseSize(itemId), multiplier);
                if (deliveryPackage.grids[i].stackSize != capacity)
                {
                    deliveryPackage.grids[i].stackSize = capacity;
                }
            }
        }

        internal static void RefreshPlayerStorages()
        {
            if (GameMain.data == null)
            {
                return;
            }
            RefreshPlayerStorages(GameMain.mainPlayer, true);
        }
    }
}
