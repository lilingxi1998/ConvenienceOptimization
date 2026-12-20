using System;
using HarmonyLib;

namespace ConvenienceOptimization
{
    // 在每个工厂读入后迁移，包括非本地星球；不改存档格式，也不依赖选矿开关。
    [HarmonyPatch]
    internal static class OilBindingMigration
    {
        internal static void Convert(ref MinerComponent miner, int period)
        {
            if (miner.period != period)
            {
                miner.time = miner.period > 0 ? (int)Math.Min(int.MaxValue,
                    (long)Math.Max(0, miner.time) * period / miner.period) : 0;
                miner.period = period;
            }
            miner.type = EMinerType.Oil;
            miner.currentVeinIndex = 0;
            miner.minimumVeinAmount = int.MaxValue;
            miner.totalVeinAmount = 0;
        }

        private static void Unbind(ref MinerComponent miner, PrefabDesc desc)
        {
            miner.type = EMinerType.Vein;
            miner.period = desc.minerPeriod;
            miner.veinCount = miner.currentVeinIndex = miner.time = 0;
            miner.minimumVeinAmount = 0;
            miner.totalVeinAmount = 0;
            miner.DetermineState();
        }

        [HarmonyPostfix, HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.Import))]
        internal static void AfterImport(PlanetFactory __instance)
        {
            var system = __instance.factorySystem;
            var pool = __instance.veinPool;
            if (system?.minerPool == null || pool == null) return;
            int converted = 0;
            for (int i = 1; i < system.minerCursor; i++)
            {
                ref var miner = ref system.minerPool[i];
                if (miner.id != i || (miner.type != EMinerType.Oil && miner.type != EMinerType.Vein)) continue;
                int count = Math.Min(miner.veinCount, miner.veins?.Length ?? 0);
                if (miner.type == EMinerType.Vein)
                {
                    // 旧版油矿机没有额外标记。跳过无效首井，但绝不转换正常的固体矿机。
                    bool oil = false;
                    for (int j = 0; j < count; j++)
                    {
                        int id = miner.veins[j];
                        if (id <= 0 || id >= pool.Length || pool[id].id != id) continue;
                        oil = pool[id].type == EVeinType.Oil;
                        if (!oil || pool[id].amount > 0) break;
                    }
                    if (!oil) continue;
                }
                var desc = MinerVeinReconfigFeature.GetMinerPrefabDesc(__instance, miner);
                if (desc == null || !desc.veinMiner) continue;
                int valid = 0;
                for (int j = 0; j < count; j++)
                {
                    int id = miner.veins[j];
                    if (MinerOilPatch.WellAmount(pool, id) > 0) miner.veins[valid++] = id;
                }
                miner.veinCount = valid;
                if (valid == 0) Unbind(ref miner, desc);
                else
                {
                    if (miner.type == EMinerType.Vein) converted++;
                    Convert(ref miner, MinerOilPatch.OilPeriod());
                }
            }
            if (converted > 0) ConvenienceOptimizationPlugin.LogMigration(converted);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(MinerComponent), nameof(MinerComponent.NotifyVeinRemoved))]
        internal static void AfterRemoval(ref MinerComponent __instance, PlanetFactory factory)
        {
            if (__instance.type != EMinerType.Oil || __instance.veinCount != 0) return;
            var desc = MinerVeinReconfigFeature.GetMinerPrefabDesc(factory, __instance);
            if (desc != null && desc.veinMiner) Unbind(ref __instance, desc);
        }
    }
}
