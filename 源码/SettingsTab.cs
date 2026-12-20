using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using UXAssist.Common;
using UXAssist.UI;
using static ConvenienceOptimization.ConvenienceOptimizationPlugin;

namespace ConvenienceOptimization
{
    internal static class SettingsTab
    {
        private const string MenuLabelKey = "convenience-optimization";
        private const string ItemStackTitleKey = "item-stack-multiplier";
        private const string PlanetwideMiningTitleKey = "planetwide-mining";
        private const string IgnoreGroundTitleKey = "ignore-ground-support";
        private const int FontSize = 16;

        private static MySlider _itemStackMultiplierSlider;

        internal static void RegisterTranslations()
        {
            I18N.Init();
            I18N.Add(MenuLabelKey, "Convenience Optimization", "便利性优化");
            I18N.Add(ItemStackTitleKey, "Item Stack Multiplier", "物品堆叠倍率");
            I18N.Add(PlanetwideMiningTitleKey, "Planetwide Mining", "星球采矿");
            I18N.Add(IgnoreGroundTitleKey, "Ignore Ground Support", "无需地基建造");
            I18N.Apply();
        }

        internal static void Create(MyConfigWindow wnd, RectTransform trans)
        {
            wnd.AddSplitter(trans, 10f);
            wnd.AddTabGroup(trans, MenuLabelKey, "tab-group-convenience-optimization");
            RectTransform tab = wnd.AddTab(trans, MenuLabelKey);

            const float leftX = 10f;
            const float top = 10f;
            const float rowHeight = 36f;
            wnd.AddCheckBox(leftX, top, tab, ItemStackMultiplierEnabled, ItemStackTitleKey, FontSize);
            _itemStackMultiplierSlider = wnd.AddSlider(
                leftX + 200f,
                top + 8f,
                tab,
                ItemStackMultiplierValue,
                new ItemStackMultiplierMapper(),
                "0",
                200f);
            SetSliderEnabled(ItemStackMultiplierEnabled.Value);
            RefreshSliderFill();
            wnd.AddCheckBox(leftX, top + rowHeight, tab, PlanetwideMiningEnabled, PlanetwideMiningTitleKey, FontSize);
            wnd.AddCheckBox(leftX, top + 2 * rowHeight, tab, IgnoreGroundSupportEnabled, IgnoreGroundTitleKey, FontSize);
        }

        internal static void Clear()
        {
            _itemStackMultiplierSlider = null;
        }

        internal static void SetSliderEnabled(bool enabled)
        {
            _itemStackMultiplierSlider?.SetEnable(enabled);
        }

        internal static void RefreshSliderFill()
        {
            if (_itemStackMultiplierSlider == null || _itemStackMultiplierSlider.slider == null)
            {
                return;
            }

            Image fillImage = _itemStackMultiplierSlider.slider.fillRect != null
                ? _itemStackMultiplierSlider.slider.fillRect.GetComponent<Image>()
                : null;
            if (fillImage == null)
            {
                return;
            }

            // 最小倍率 1 时隐藏滑块的填充段，避免左侧出现残留的灰色色块。
            bool showFill = ItemStackMultiplierEnabled != null
                && ItemStackMultiplierEnabled.Value
                && ItemStackMultiplierValue != null
                && ItemStackMultiplierValue.Value > ItemStackMultiplierFeature.MinMultiplier;
            fillImage.enabled = showFill;
        }

        // 滑块左半段线性映射 1..10，右半段线性映射 10..100。
        // 配置值仍是 1..100 的整数，滑块内部位置使用 0..1000，物理中点对应 10。
        private sealed class ItemStackMultiplierMapper : MyWindow.ValueMapper<int>
        {
            private const int MidIndex = 500;

            public override int Min => 0;
            public override int Max => MidIndex * 2;

            public override int IndexToValue(int index)
            {
                int clamped = index < Min ? Min : (index > Max ? Max : index);
                if (clamped <= MidIndex)
                {
                    double ratio = (double)clamped / MidIndex;
                    return (int)Math.Round(1d + 9d * ratio, MidpointRounding.AwayFromZero);
                }

                double rightRatio = (double)(clamped - MidIndex) / MidIndex;
                return (int)Math.Round(10d + 90d * rightRatio, MidpointRounding.AwayFromZero);
            }

            public override int ValueToIndex(int value)
            {
                int clamped = ItemStackMultiplierFeature.ClampMultiplier(value);
                if (clamped <= 10)
                {
                    return (int)Math.Round(
                        (clamped - 1) * (double)MidIndex / 9d,
                        MidpointRounding.AwayFromZero);
                }

                return MidIndex + (int)Math.Round(
                    (clamped - 10) * (double)MidIndex / 90d,
                    MidpointRounding.AwayFromZero);
            }

            public override string FormatValue(string format, int value)
            {
                return value.ToString(CultureInfo.CurrentCulture);
            }
        }
    }
}
