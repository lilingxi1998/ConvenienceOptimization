using HarmonyLib;

namespace ConvenienceOptimization
{
    [HarmonyPatch(typeof(UIMinerWindow), "_OnOpen")]
    internal static class MinerVeinUIMinerWindowOpenPatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            MinerVeinPanelButtons.BeginOpen<UIMinerWindow>();
        }

        [HarmonyPostfix]
        private static void Postfix(UIMinerWindow __instance)
        {
            MinerVeinPanelButtons.OnOpen(__instance, __instance.veinGroup);
        }
    }

    [HarmonyPatch(typeof(UIMinerWindow), "OnMinerIdChange")]
    internal static class MinerVeinUIMinerWindowChangePatch
    {
        [HarmonyPostfix]
        private static void Postfix(UIMinerWindow __instance)
        {
            MinerVeinPanelButtons.Refresh(__instance, __instance.veinGroup);
        }
    }

    [HarmonyPatch(typeof(UIMinerWindow), "_OnUpdate")]
    internal static class MinerVeinUIMinerWindowUpdatePatch
    {
        [HarmonyPostfix]
        private static void Postfix(UIMinerWindow __instance)
        {
            MinerVeinPanelButtons.Refresh(__instance, __instance.veinGroup);
        }
    }

    [HarmonyPatch(typeof(UIVeinCollectorPanel), "_OnOpen")]
    internal static class MinerVeinUIVeinCollectorOpenPatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            MinerVeinPanelButtons.BeginOpen<UIVeinCollectorPanel>();
        }

        [HarmonyPostfix]
        private static void Postfix(UIVeinCollectorPanel __instance)
        {
            MinerVeinPanelButtons.OnOpen(__instance, __instance.veinGroup);
        }
    }

    [HarmonyPatch(typeof(UIVeinCollectorPanel), "OnMinerIdChange")]
    internal static class MinerVeinUIVeinCollectorChangePatch
    {
        [HarmonyPostfix]
        private static void Postfix(UIVeinCollectorPanel __instance)
        {
            MinerVeinPanelButtons.Refresh(__instance, __instance.veinGroup);
        }
    }

    [HarmonyPatch(typeof(UIVeinCollectorPanel), "_OnUpdate")]
    internal static class MinerVeinUIVeinCollectorUpdatePatch
    {
        [HarmonyPostfix]
        private static void Postfix(UIVeinCollectorPanel __instance)
        {
            MinerVeinPanelButtons.Refresh(__instance, __instance.veinGroup);
        }
    }
}
