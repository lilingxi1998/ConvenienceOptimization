namespace ConvenienceOptimization
{
    // 手动与蓝图共用开关，最终判定和提示由游戏生成。
    internal static class IgnoreGroundCommon
    {
        internal static bool IsEnabled => ConvenienceOptimizationPlugin.IgnoreGroundSupportEnabled?.Value == true;
    }
}
