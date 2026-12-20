namespace ConvenienceOptimization
{
    // 只处理大型矿机的站点与采集槽；不修改矿机本身的采集状态。
    internal static class VeinCollectorLogistics
    {
        internal static StationComponent FindStation(PlanetFactory factory, int minerId, int entityId)
        {
            if (factory == null || factory.entityPool == null || factory.transport == null
                || factory.transport.stationPool == null
                || entityId <= 0 || entityId >= factory.entityPool.Length)
            {
                return null;
            }
            int stationId = factory.entityPool[entityId].stationId;
            StationComponent[] stationPool = factory.transport.stationPool;
            if (stationId <= 0 || stationId >= stationPool.Length)
            {
                return null;
            }
            StationComponent station = stationPool[stationId];
            if (station == null || station.id != stationId || !station.isVeinCollector || station.minerId != minerId)
            {
                return null;
            }
            return station;
        }

        private static bool HasCollectionSlot(StationComponent station)
        {
            return station.storage != null && station.storage.Length > 0
                && station.collectionIds != null && station.collectionIds.Length > 0;
        }

        // 按站点面板计算。UXAssist 允许物流溢出时，非蓝图调用不会自动封顶。
        internal static bool TryGetCapacity(PlanetFactory factory, StationComponent station, out int capacity)
        {
            capacity = 0;
            if (station == null) return true; // 普通矿机
            if (!HasCollectionSlot(station) || station.entityId <= 0 || station.entityId >= factory.entityPool.Length)
                return false;
            var desc = LDB.items.Select(factory.entityPool[station.entityId].protoId)?.prefabDesc;
            var history = GameMain.history;
            if (desc == null || history == null || desc.stationMaxItemCount <= 0) return false;
            long total = (long)desc.stationMaxItemCount + history.localStationExtraStorage;
            if (total <= 0 || total >= int.MaxValue) return false;
            capacity = (int)total;
            return true;
        }

        internal static bool HasMismatch(StationComponent station, int productId)
        {
            if (station == null || !HasCollectionSlot(station))
            {
                return false;
            }
            return station.storage[0].itemId != productId || station.collectionIds[0] != productId
                || station.storage[0].max == int.MaxValue;
        }

        internal static void Sync(PlanetFactory factory, StationComponent station, int productId, int capacity, bool resetSlot)
        {
            if (station == null || factory == null || factory.transport == null
                || productId <= 0 || capacity <= 0 || !HasCollectionSlot(station))
            {
                return;
            }

            if (resetSlot || station.storage[0].itemId != productId)
            {
                // 切换后只仓储，不继承旧物品的供应设置。
                // 物品不同时由原版返还库存；预填物品相同则只更新上限和模式。
                factory.transport.SetStationStorage(
                    station.id,
                    0,
                    productId,
                    capacity,
                    ELogisticStorage.None,
                    ELogisticStorage.None,
                    GameMain.mainPlayer);
                // 供需切到仓储的配对刷新由 SetStationStorage 负责，仓储之间切换无需重配。
                station.storage[0].keepMode = 0;
                station.storage[0].keepIncRatio = 0f;
            }
            else if (station.storage[0].max == int.MaxValue)
            {
                // 仅修复 0.9.0 写入的异常上限，不动库存、供需、订单或用户自定义限额。
                station.storage[0].max = capacity;
                if (station.collectionIds[0] == productId) return;
            }

            station.collectionIds[0] = productId;
            if (station.currentCollections != null && station.currentCollections.Length > 0)
            {
                station.currentCollections[0] = 0f;
            }
        }
    }
}
