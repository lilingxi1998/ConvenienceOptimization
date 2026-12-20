using System;
using System.Collections.Generic;

namespace ConvenienceOptimization
{
    // 采矿机面板“选择矿脉”功能的核心逻辑。
    // 选择当前星球上已有的矿种，把一台矿机绑定到该矿种的全部可用矿脉。
    // 矿机的持久状态仍只使用原版 MinerComponent.veins/veinCount 等，不新增存档字段。
    internal static class MinerVeinReconfigFeature
    {
        // 抽水模式的固定基础采集速度：1800/分钟（speed=10000、采矿科技 100% 时）。
        // 原版 Water 分支每 tick 累加 power * speedDamper * speed * miningSpeed，
        // 满 period 产出 1 件，因此 period = 36000000 / 1800 = 20000；
        // 采矿科技 miningSpeedScale 仍由原版公式自动相乘。
        private const int WaterBasePeriod = 20_000;

        internal static bool CanConfigureMiner(PlanetFactory factory, int minerId)
        {
            if (!ConvenienceOptimizationPlugin.IsPlanetwideMiningEnabled
                || factory == null || factory.factorySystem == null)
            {
                return false;
            }
            FactorySystem factorySystem = factory.factorySystem;
            if (minerId <= 0 || factorySystem.minerPool == null || minerId >= factorySystem.minerPool.Length)
            {
                return false;
            }
            ref readonly MinerComponent miner = ref factorySystem.minerPool[minerId];
            if (miner.id != minerId)
            {
                return false;
            }
            if (miner.type == EMinerType.Vein)
            {
                return true;
            }
            if (miner.type != EMinerType.Water && miner.type != EMinerType.Oil)
            {
                return false;
            }
            // 排除原版抽油机和抽水站。
            PrefabDesc prefabDesc = GetMinerPrefabDesc(factory, miner);
            return prefabDesc != null && prefabDesc.veinMiner;
        }

        internal static PrefabDesc GetMinerPrefabDesc(PlanetFactory factory, in MinerComponent miner)
        {
            if (factory == null || factory.entityPool == null || LDB.models == null
                || miner.entityId <= 0 || miner.entityId >= factory.entityPool.Length)
            {
                return null;
            }
            int modelIndex = factory.entityPool[miner.entityId].modelIndex;
            ModelProto modelProto = LDB.models.Select(modelIndex);
            return modelProto != null ? modelProto.prefabDesc : null;
        }

        private static int GetBoundVeinCount(int[] veinIds, int veinCount)
        {
            return veinIds == null ? 0 : Math.Min(Math.Max(veinCount, 0), veinIds.Length);
        }

        private static HashSet<int> GetBoundVeinSet(int[] veinIds, int count)
        {
            HashSet<int> ids = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                if (veinIds[i] > 0)
                {
                    ids.Add(veinIds[i]);
                }
            }
            return ids;
        }

        private static void ReturnPendingProducts(FactorySystem factorySystem, int minerId, in MinerComponent miner)
        {
            if (miner.productId > 0 && miner.productCount > 0)
            {
                // 原版会修改矿机池。调用方在更新矿脉显示后统一重读，不能将旧副本写回。
                factorySystem.TakeBackItems_Miner(GameMain.mainPlayer, minerId);
            }
        }

        private static void ClearRemovedVeinDisplays(PlanetFactory factory, int entityId,
            int[] oldVeinIds, int oldCount, HashSet<int> retainedIds)
        {
            // 按旧数组的原始顺序逐项解绑；切换到抽水时不保留任何矿脉。
            for (int i = 0; i < oldCount; i++)
            {
                int oldVeinId = oldVeinIds[i];
                if (oldVeinId > 0 && (retainedIds == null || !retainedIds.Contains(oldVeinId)))
                {
                    factory.RefreshVeinMiningDisplay(oldVeinId, 0, entityId);
                }
            }
        }

        private static void ResetMiningProgress(PlanetFactory factory, ref MinerComponent miner)
        {
            miner.currentVeinIndex = 0;
            miner.time = 0;
            miner.costFrac = 0.0;
            miner.productId = 0;
            miner.productCount = 0;
            miner.GetMinimumVeinAmount(factory, factory.veinPool);
        }

        private static void CommitMiner(PlanetFactory factory, FactorySystem factorySystem,
            int minerId, ref MinerComponent miner, int entityId, int productId)
        {
            // 先写回矿机，再在池中刷新工作状态与耗电比例，最后更新实体图标。
            factorySystem.minerPool[minerId] = miner;
            if (factory.powerSystem != null && factory.powerSystem.consumerPool != null)
            {
                factorySystem.minerPool[minerId].SetPCState(factory.powerSystem.consumerPool);
            }
            if (factory.entitySignPool != null && entityId > 0 && entityId < factory.entitySignPool.Length)
            {
                factory.entitySignPool[entityId].iconId0 = (uint)productId;
                factory.entitySignPool[entityId].iconType = productId != 0 ? 1u : 0u;
            }
        }

        internal static bool TryChangeMinerVeinType(PlanetFactory factory, int minerId, EVeinType type)
        {
            if (type == EVeinType.None || !CanConfigureMiner(factory, minerId))
            {
                return false;
            }

            int[] newVeinIds = PlanetResources.CollectVeinIds(factory, type);
            if (newVeinIds.Length == 0)
            {
                return false;
            }

            FactorySystem factorySystem = factory.factorySystem;
            MinerComponent miner = factorySystem.minerPool[minerId];
            if (miner.entityId <= 0)
            {
                return false;
            }

            int entityId = miner.entityId;
            int newProductId = factory.veinPool[newVeinIds[0]].productId;
            StationComponent veinCollectorStation = VeinCollectorLogistics.FindStation(factory, minerId, entityId);
            if (!VeinCollectorLogistics.TryGetCapacity(factory, veinCollectorStation, out int capacity)) return false;
            int[] oldVeinIds = miner.veins;
            int oldCount = GetBoundVeinCount(oldVeinIds, miner.veinCount);
            HashSet<int> oldSet = GetBoundVeinSet(oldVeinIds, oldCount);
            HashSet<int> newSet = new HashSet<int>(newVeinIds);
            bool veinsUnchanged = oldSet.SetEquals(newSet);
            var targetType = type == EVeinType.Oil ? EMinerType.Oil : EMinerType.Vein;
            int period = targetType == EMinerType.Oil ? MinerOilPatch.OilPeriod()
                : GetMinerPrefabDesc(factory, miner)?.minerPeriod ?? 0;
            if (period <= 0) return false;
            if (veinsUnchanged && targetType == EMinerType.Oil && miner.type == EMinerType.Vein)
            {
                OilBindingMigration.Convert(ref factorySystem.minerPool[minerId], period);
            }
            if (veinsUnchanged
                && (newProductId <= 0 || !VeinCollectorLogistics.HasMismatch(veinCollectorStation, newProductId)))
            {
                // 已经绑定的是该矿种的全部可用矿脉，不重复刷新或返还产物。
                return true;
            }

            if (!veinsUnchanged)
            {
                ReturnPendingProducts(factorySystem, minerId, miner);
                ClearRemovedVeinDisplays(factory, entityId, oldVeinIds, oldCount, newSet);
                foreach (int newVeinId in newVeinIds)
                {
                    if (!oldSet.Contains(newVeinId))
                    {
                        factory.RefreshVeinMiningDisplay(newVeinId, entityId, 0);
                    }
                }

                miner = factorySystem.minerPool[minerId];
                miner.type = targetType;
                miner.period = period;
                miner.veins = newVeinIds;
                miner.veinCount = newVeinIds.Length;
                ResetMiningProgress(factory, ref miner);
                miner.GetTotalVeinAmount(factory.veinPool);
                CommitMiner(factory, factorySystem, minerId, ref miner, entityId, newProductId);
            }

            // 大矿机的采集产物先进入 MinerComponent 的临时产物位，再由原版 UpdateVeinCollection
            // 转入 StationComponent.storage[0]。同矿种补绑不重置容量和物流模式。
            if (veinCollectorStation != null)
            {
                // 空放或抽水时没有绑定矿脉，蓝图却可能已预填同一物品；首次选矿也要重置。
                VeinCollectorLogistics.Sync(factory, veinCollectorStation, newProductId, capacity, resetSlot: oldSet.Count == 0);
            }
            return true;
        }

        // 把矿机（普通采矿机/大型采矿机）切换为抽水状态：沿用原版 EMinerType.Water 的产液逻辑。
        // 采集基础速度固定为 1800/分钟（period=WaterBasePeriod，speed=10000 时），
        // 原版 Water 分支会自动乘以采矿科技 miningSpeedScale；speed 保持原值（大型采矿机站点速度设置继续有效）。
        internal static bool TryChangeMinerToWater(PlanetFactory factory, int minerId)
        {
            if (!CanConfigureMiner(factory, minerId))
            {
                return false;
            }
            int waterItemId = PlanetResources.GetWaterItemId(factory);
            if (waterItemId <= 0)
            {
                return false;
            }

            FactorySystem factorySystem = factory.factorySystem;
            MinerComponent miner = factorySystem.minerPool[minerId];
            if (miner.entityId <= 0)
            {
                return false;
            }
            int entityId = miner.entityId;
            PrefabDesc prefabDesc = GetMinerPrefabDesc(factory, miner);
            if (prefabDesc == null || !prefabDesc.veinMiner)
            {
                return false;
            }
            StationComponent veinCollectorStation = VeinCollectorLogistics.FindStation(factory, minerId, entityId);
            if (!VeinCollectorLogistics.TryGetCapacity(factory, veinCollectorStation, out int capacity)) return false;

            if (miner.type == EMinerType.Water)
            {
                // 已经处于抽水状态：大矿机物流栏若不一致则修复，否则不改动。
                if (veinCollectorStation != null
                    && VeinCollectorLogistics.HasMismatch(veinCollectorStation, waterItemId))
                {
                    VeinCollectorLogistics.Sync(factory, veinCollectorStation, waterItemId, capacity, resetSlot: false);
                }
                return true;
            }
            if (miner.type != EMinerType.Vein && miner.type != EMinerType.Oil)
            {
                return false;
            }

            int[] oldVeinIds = miner.veins;
            int oldCount = GetBoundVeinCount(oldVeinIds, miner.veinCount);
            ReturnPendingProducts(factorySystem, minerId, miner);
            ClearRemovedVeinDisplays(factory, entityId, oldVeinIds, oldCount, null);

            miner = factorySystem.minerPool[minerId];
            miner.type = EMinerType.Water;
            miner.period = WaterBasePeriod;
            miner.veins = null;
            miner.veinCount = 0;
            ResetMiningProgress(factory, ref miner);
            miner.totalVeinAmount = 0L;
            CommitMiner(factory, factorySystem, minerId, ref miner, entityId, waterItemId);

            // 大型采矿机的物流栏同步为新液体，使原版 UpdateVeinCollection 能把产物送入物流栏。
            if (veinCollectorStation != null)
            {
                VeinCollectorLogistics.Sync(factory, veinCollectorStation, waterItemId, capacity, resetSlot: true);
            }
            return true;
        }
    }
}
