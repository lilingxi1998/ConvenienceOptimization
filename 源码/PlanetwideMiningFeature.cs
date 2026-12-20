namespace ConvenienceOptimization
{
    // 手动建造与蓝图粘贴共用。附近有矿时沿用原版绑定，建成后再由面板选矿。
    internal static class PlanetwideMiningFeature
    {
        private const int CollectorVeinParamOffset = 2048;

        private static bool IsVeinMiner(BuildPreview preview)
        {
            return preview != null && preview.desc != null && preview.desc.veinMiner;
        }

        // 保留原版 paramCount 非零的分支，只对无矿的普通和大型矿机放宽 NeedResource。
        internal static bool ShouldAllowVeinlessMiner(int paramCount, BuildPreview preview)
        {
            if (paramCount != 0)
            {
                return true;
            }

            if (!ConvenienceOptimizationPlugin.IsPlanetwideMiningEnabled || !IsVeinMiner(preview))
            {
                return false;
            }

            // 大型矿机的前 2048 个参数槽不属于矿脉，槽位不足会使原版计算出负的矿脉数量。
            if (preview.desc.isVeinCollector && preview.paramCount < CollectorVeinParamOffset)
            {
                return false;
            }

            PlanetData planet = GameMain.localPlanet;
            return planet != null && planet.type != EPlanetType.Gas;
        }
    }
}
