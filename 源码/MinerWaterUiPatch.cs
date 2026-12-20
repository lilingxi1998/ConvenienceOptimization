using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ConvenienceOptimization
{
    // 总控面板“高级采矿机”条目按 veinCount 判断矿脉耗尽警告；抽水状态（EMinerType.Water）没有矿脉，
    // 原版会把 veinCount==0 误判为“矿脉全部耗尽”。这里仅在矿机为 Water 时隐藏该警告，并显示星球的液体图标。
    [HarmonyPatch(typeof(UIControlPanelAdvancedMinerEntry), "_OnUpdate")]
    internal static class MinerWaterAdvancedMinerEntryPatch
    {
        // 真实 Assembly-CSharp 中该字段为非 public（反编译用的 publicized 程序集显示为 public），
        // 独立程序集直接访问会触发 FieldAccessException，因此通过反射读取。
        private static readonly FieldInfo EntryFactoryField = typeof(UIControlPanelAdvancedMinerEntry).GetField(
            "factory",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static bool _refreshErrorLogged;

        static MinerWaterAdvancedMinerEntryPatch()
        {
            if (EntryFactoryField == null)
            {
                ConvenienceOptimizationPlugin.LogWarning(
                    "未找到 UIControlPanelAdvancedMinerEntry.factory，无法修正总控面板的抽水矿机显示。");
            }
        }

        [HarmonyPostfix]
        private static void Postfix(UIControlPanelAdvancedMinerEntry __instance)
        {
            try
            {
                ItemProto itemProto = GetWaterItem(__instance);
                if (itemProto != null)
                {
                    ShowWaterItem(__instance, itemProto);
                }
            }
            catch (Exception ex)
            {
                ConvenienceOptimizationPlugin.LogErrorOnce(ref _refreshErrorLogged, "刷新总控面板抽水矿机显示失败", ex);
            }
        }

        // 已在抽水的矿机始终按液体显示，不受星球采矿开关影响。
        private static ItemProto GetWaterItem(UIControlPanelAdvancedMinerEntry entry)
        {
            if (entry == null)
            {
                return null;
            }
            StationComponent station = entry.station;
            PlanetFactory factory = EntryFactoryField != null
                ? EntryFactoryField.GetValue(entry) as PlanetFactory
                : null;
            if (station == null || factory == null || factory.factorySystem == null || factory.planet == null)
            {
                return null;
            }

            MinerComponent[] minerPool = factory.factorySystem.minerPool;
            int minerId = station.minerId;
            if (minerPool == null || minerId <= 0 || minerId >= minerPool.Length)
            {
                return null;
            }
            ref readonly MinerComponent miner = ref minerPool[minerId];
            if (miner.id != minerId || miner.type != EMinerType.Water)
            {
                return null;
            }

            int waterItemId = factory.planet.waterItemId;
            return waterItemId > 0 ? LDB.items.Select(waterItemId) : null;
        }

        private static void ShowWaterItem(UIControlPanelAdvancedMinerEntry entry, ItemProto itemProto)
        {
            if (entry.warningItemCanvasGroup != null)
            {
                entry.warningItemCanvasGroup.alpha = 0f;
            }
            if (entry.warningText != null && !string.IsNullOrEmpty(entry.warningText.text))
            {
                entry.warningText.text = "";
            }
            if (entry.minerItemImage != null)
            {
                entry.minerItemImage.sprite = itemProto.iconSprite;
                entry.minerItemImage.color = Color.white;
            }
            if (entry.veinAmountText != null)
            {
                entry.veinAmountText.text = "";
            }
        }
    }
}
