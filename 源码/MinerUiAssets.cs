using UnityEngine;
using UnityEngine.UI;

namespace ConvenienceOptimization
{
    // 每次打开矿机面板解析一次。九宫格只借用模板，每次打开仍创建自己的按钮。
    internal sealed class MinerUiAssets
    {
        internal readonly Transform Empty;
        internal readonly Transform Gear;
        internal readonly Transform Selected;
        private readonly Text _countTemplate;
        private readonly Font _font;

        internal MinerUiAssets(MonoBehaviour panel)
        {
            UIAssemblerWindow assembler = MinerUiSources.GetAssemblerWindow();
            Transform recipe = assembler != null ? assembler.recipeGroup : null;
            Empty = FindImage(recipe, "circle-back");
            Gear = FindImage(recipe, "circle");
            Selected = FindImage(assembler != null ? assembler.produceGroup : null, "circle-back");

            UIMinerWindow window = MinerUiSources.GetMinerWindow();
            Text template = window != null ? window.veinAmountText : null;
            _countTemplate = template != null && template.font != null ? template : null;
            Text sample = _countTemplate != null ? _countTemplate : panel.GetComponentInChildren<Text>(true);
            _font = sample != null ? sample.font : null;
        }

        private static Transform FindImage(Transform parent, string name)
        {
            Transform source = parent != null ? parent.Find(name) : null;
            Image image = source is RectTransform ? source.GetComponent<Image>() : null;
            return image != null && image.sprite != null ? source : null;
        }

        internal bool SameEntrance(MinerUiAssets previous)
        {
            return previous != null && ReferenceEquals(Empty, previous.Empty)
                && ReferenceEquals(Gear, previous.Gear) && ReferenceEquals(Selected, previous.Selected)
                && (Gear != null || ReferenceEquals(_font, previous._font));
        }

        internal static GameObject CreateBackdrop(Transform template, Transform parent)
        {
            if (template != null)
            {
                return Object.Instantiate(template.gameObject, parent, false);
            }

            var fallback = new GameObject("backdrop", typeof(RectTransform), typeof(Image));
            fallback.layer = parent.gameObject.layer;
            fallback.transform.SetParent(parent, false);
            fallback.GetComponent<Image>().color = new Color(0.08f, 0.17f, 0.22f, 0.75f);
            return fallback;
        }

        internal GameObject CreateCount(Transform parent)
        {
            return _countTemplate != null
                ? Object.Instantiate(_countTemplate.gameObject, parent, false)
                : CreateText(parent).gameObject;
        }

        internal GameObject CreateQuestionMark(Transform parent, float size)
        {
            Text text = CreateText(parent);
            text.text = "?";
            text.fontSize = (int)(size * 0.7f);
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.rectTransform.sizeDelta = new Vector2(size, size);
            return text.gameObject;
        }

        private Text CreateText(Transform parent)
        {
            var child = new GameObject("placeholder", typeof(RectTransform), typeof(Text));
            child.layer = parent.gameObject.layer;
            child.transform.SetParent(parent, false);
            Text text = child.GetComponent<Text>();
            text.font = _font;
            text.raycastTarget = false;
            return text;
        }
    }
}
