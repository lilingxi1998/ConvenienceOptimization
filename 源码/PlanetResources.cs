using System;
using System.Collections.Generic;

namespace ConvenienceOptimization
{
    // 只查询当前星球的资源，不持有矿池快照，也不改变矿机绑定。
    internal static class PlanetResources
    {
        // 当前星球可抽取的液体物品 ID（水 1000 / 硫酸 1116）；没有可抽取液体（waterItemId<=0）时返回 0。
        internal static int GetWaterItemId(PlanetFactory factory)
        {
            PlanetData planet = factory != null ? factory.planet : null;
            if (planet == null || planet.waterItemId <= 0)
            {
                return 0;
            }
            return LDB.items != null && LDB.items.Select(planet.waterItemId) != null ? planet.waterItemId : 0;
        }

        // 面板统计和点击收集都排除空槽与已耗尽的矿脉。
        private static bool IsAvailableVein(VeinData[] veinPool, int id)
        {
            return veinPool[id].id == id && veinPool[id].amount > 0;
        }

        // 每次打开只扫描一次。按枚举值存放角标数量，显示顺序不依赖矿脉在池中的位置。
        internal static int[] CountVeinsByType(PlanetFactory factory)
        {
            var counts = new int[(int)EVeinType.Max];
            VeinData[] veinPool = factory?.veinPool;
            if (veinPool == null)
            {
                return counts;
            }

            for (int i = 1; i < veinPool.Length; i++)
            {
                int type = (int)veinPool[i].type;
                if (type > 0 && type < counts.Length && IsAvailableVein(veinPool, i))
                {
                    counts[type]++;
                }
            }
            return counts;
        }

        // 点击时重新读取矿池，不能依赖打开窗口时的统计（沙盒可增删矿脉）。
        internal static int[] CollectVeinIds(PlanetFactory factory, EVeinType type)
        {
            if (factory == null || factory.veinPool == null)
            {
                return Array.Empty<int>();
            }
            VeinData[] veinPool = factory.veinPool;
            List<int> ids = new List<int>();
            for (int i = 1; i < veinPool.Length; i++)
            {
                if (veinPool[i].type == type && IsAvailableVein(veinPool, i))
                {
                    ids.Add(i);
                }
            }
            return ids.ToArray();
        }

        internal static string GetVeinTypeName(EVeinType type)
        {
            VeinProto proto = LDB.veins.Select((int)type);
            if (proto != null && !string.IsNullOrEmpty(proto.name))
            {
                return proto.name;
            }
            return type.ToString();
        }
    }
}
