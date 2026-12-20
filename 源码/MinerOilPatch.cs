using System;
using System.Globalization;
using HarmonyLib;
using UnityEngine.UI;

namespace ConvenienceOptimization
{
    // 真机按 Oil 存档；无插件时由原版采首井。有插件时用单井副本逐井调用。
    // 不依赖配置开关：关闭选矿入口后，存档中已绑定油井的矿机仍须遵守油井保底。
    [HarmonyPatch(typeof(MinerComponent), nameof(MinerComponent.InternalUpdate))]
    internal static class MinerOilPatch
    {
        private const int MinimumOil = 2500;
        private const int BasePeriod = 600_000;
        private const double WorkPerMinute = 60d * BasePeriod;

        // 原版同时有单线程和并行采集路径。只借用一个井号，绝不交换真实矿机的数组元素。
        [ThreadStatic]
        private static int[] _singleWell;

        internal static int OilPeriod()
        {
            int period = LDB.items.Select(ItemProto.kOilMinerId)?.prefabDesc?.minerPeriod ?? 0;
            return period > 0 ? period : BasePeriod;
        }

        private static bool IsOilMiner(PlanetFactory factory, ref MinerComponent miner, VeinData[] pool)
        {
            if (miner.type != EMinerType.Oil || miner.veinCount <= 0 || miner.veins == null
                || miner.veinCount > miner.veins.Length || pool == null)
            {
                return false;
            }
            return MinerVeinReconfigFeature.GetMinerPrefabDesc(factory, miner)?.veinMiner == true;
        }

        private static bool IsOilWell(VeinData[] pool, int id)
        {
            return id > 0 && id < pool.Length && pool[id].id == id && pool[id].type == EVeinType.Oil;
        }

        internal static int WellAmount(VeinData[] pool, int id)
        {
            return IsOilWell(pool, id) ? pool[id].amount : 0;
        }

        [HarmonyPrefix]
        private static bool Prefix(ref MinerComponent __instance, PlanetFactory factory, VeinData[] veinPool,
            float power, float miningRate, float miningSpeed, int[] productRegister, ref uint __result)
        {
            // 副本进入原版 Oil 分支，原油萃取站、抽水和普通矿物均不拦截。
            if (__instance.type != EMinerType.Oil || ReferenceEquals(__instance.veins, _singleWell)) return true;
            if (__instance.veinCount == 1 && __instance.veins != null && __instance.veins.Length > 0
                && WellAmount(veinPool, __instance.veins[0]) >= MinimumOil) return true;
            if (!IsOilMiner(factory, ref __instance, veinPool))
            {
                return true;
            }
            __result = 0;
            if (power < 0.1f || __instance.period <= 0)
            {
                return false;
            }

            // 两条调度路径已按 Oil 类型传入耗油率，不能再次折算。
            __result = Pump(ref __instance, factory, veinPool, power, miningRate, miningSpeed, productRegister);
            return false;
        }

        private static uint Pump(ref MinerComponent miner, PlanetFactory factory, VeinData[] pool,
            float power, float oilRate, float miningSpeed, int[] productRegister)
        {
            int initialCount = miner.productCount;
            bool canProduce = initialCount < MinerComponent.kMaxStack;
            if (!canProduce && miner.time >= miner.period && miner.insertTarget <= 0) return 0;

            MinerComponent pump = miner;
            pump.veins = _singleWell ??= new int[1];
            pump.veinCount = 1;
            pump.currentVeinIndex = 0;
            pump.insertTarget = 0;

            uint running = 0;
            long flowAmount = 0;
            // 整机只按帧初库存决定是否生产。本帧已结算的井不能挤掉后续油井的份额。
            int produced = 0;
            lock (pool)
            {
                int count = miner.veinCount;
                int start = (uint)miner.currentVeinIndex < (uint)count ? miner.currentVeinIndex : 0;
                int index = start;
                for (int i = 0; i < count; i++)
                {
                    int id = miner.veins[index];
                    if (++index == count)
                    {
                        index = 0;
                    }
                    int amount = WellAmount(pool, id);
                    if (amount <= 0)
                    {
                        continue;
                    }
                    // 满仓时仍让原版积累到待结算状态，但不扣油、不增加产量。
                    if (canProduce || pump.time < miner.period)
                    {
                        pump.veins[0] = id;
                        pump.productCount = initialCount;
                        // 旧存档或沙盒可能低于保底：只补偿流速，不回写或凭空增加油井储量。
                        float speed = amount < MinimumOil ? miningSpeed * MinimumOil / amount : miningSpeed;
                        running |= pump.InternalUpdate(factory, pool, power, oilRate, speed, productRegister);
                        // 原版已登记生产统计，此处只累计临时槽增量。
                        produced += pump.productCount - initialCount;
                    }
                    int remaining = pool[id].amount;
                    flowAmount += Math.Max(MinimumOil, remaining);
                }
                // 多井共用一个产物槽；轮换起点，避免同一口井总是承担跨周期的消耗。
                if (count > 1 && produced > 0)
                {
                    miner.currentVeinIndex = (start + 1) % count;
                }
                miner.time = pump.time;
                miner.costFrac = pump.costFrac;
                miner.productId = pump.productId;
                miner.productCount = initialCount + produced;
            }

            // 逐井调用时禁止各自出带。只按整机流速执行一次原版插入，大矿机仍走物流栏。
            if (miner.productCount > 0 && miner.insertTarget > 0 && miner.productId > 0)
            {
                double perMinute = WorkPerMinute / miner.period * miningSpeed * (flowAmount * VeinData.oilSpeedMultiplier);
                int stack = Math.Min(4, (int)(Math.Min(perMinute, 7200d) - 0.01f) / 1800 + 1);
                byte send = (byte)Math.Min(miner.productCount, stack);
                miner.productCount -= factory.InsertInto(miner.insertTarget, 0, miner.productId, send, 0, out _);
                if (miner.productCount == 0)
                {
                    miner.productId = 0;
                }
            }
            return running;
        }

        internal static void RefreshDisplay(PlanetFactory factory, int minerId, Text amountText, Text speedText)
        {
            MinerComponent[] miners = factory?.factorySystem?.minerPool;
            if (miners == null || minerId <= 0 || minerId >= miners.Length || miners[minerId].id != minerId)
            {
                return;
            }
            ref MinerComponent miner = ref miners[minerId];
            VeinData[] pool = factory.veinPool;
            if (!IsOilMiner(factory, ref miner, pool) || amountText == null || speedText == null)
            {
                return;
            }

            long total = 0;
            for (int i = 0; i < miner.veinCount; i++)
            {
                int amount = WellAmount(pool, miner.veins[i]);
                if (amount > 0)
                {
                    total += Math.Max(MinimumOil, amount);
                }
            }
            float flow = total * VeinData.oilSpeedMultiplier;
            PowerSystem power = factory.powerSystem;
            int networkId = power.consumerPool[miner.pcId].networkId;
            PowerNetwork network = power.netPool[networkId];
            float ratio = networkId > 0 && network != null ? (float)network.consumerRatio : 0f;
            double speed = miner.workstate <= EWorkState.Idle || ratio < 0.1f ? 0d
                : WorkPerMinute / miner.period * flow * miner.speed * 0.0001d * miner.speedDamper * ratio * GameMain.history.miningSpeedScale;
            amountText.text = flow.ToString("0.0000", CultureInfo.CurrentCulture) + "/s";
            speedText.text = speed.ToString("0.0", CultureInfo.CurrentCulture) + Localization.Translate("每分钟");
        }
    }
}
