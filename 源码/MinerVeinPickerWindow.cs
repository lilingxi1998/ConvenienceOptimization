using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using UXAssist.UI;

namespace ConvenienceOptimization
{
    // 点击矿机矿种位入口后弹出的选矿窗口。
    // 3 列图标九宫格；最多同时显示 3 行（9 个），超过时纵向滚动。
    // 每次打开时把窗口中心定位到触发入口中心（只定位一次，不持续跟随）。
    public class MinerVeinPickerWindow : MyWindow
    {
        private const string WindowName = "ConvenienceOptimizationMinerVeinPicker";
        private const string ItemPrefix = "miner-vein-picker-item-";
        private const int Columns = 3;
        private const int VisibleRows = 3;
        private const float CellSize = 64f;
        private const float CellGap = 10f;
        private const float IconSize = 44f;
        private const float ViewportPadding = 4f;
        private const float ScrollbarWidth = 8f;
        private const float ScrollbarGap = 6f;
        private const float SidePadding = 24f;
        private const float TopPadding = 14f;
        private const float BottomPadding = 20f;

        private static MinerVeinPickerWindow _instance;
        private readonly List<GameObject> _itemObjects = new List<GameObject>();
        private RectTransform _viewportRect;
        private RectTransform _contentRect;
        private RectTransform _scrollbarRect;
        private RectTransform _anchor;
        private MinerVeinSelector _source;
        private int _entityId;
        private ScrollRect _scrollRect;
        private Scrollbar _scrollbar;
        private PlanetFactory _factory;
        private int _minerId;
        private int _waterItemId;

        internal static MinerVeinPickerWindow GetOrCreate()
        {
            if (_instance != null)
            {
                return _instance;
            }
            var window = MyWindowManager.CreateWindow<MinerVeinPickerWindow>(WindowName, "选择矿脉");
            if (window == null)
            {
                return null;
            }
            try
            {
                RectTransform root = window.GetComponent<RectTransform>();
                window.BuildViewport(root);
                window.BuildScrollbar(root);
                // 仅发布构建完成的窗口，失败时下一次点击可重新创建。
                _instance = window;
                return window;
            }
            catch (Exception ex)
            {
                ConvenienceOptimizationPlugin.LogError("创建选矿窗口控件失败: " + ex);
                MyWindowManager.DestroyWindow(window);
                return null;
            }
        }

        internal static void CloseFor(MinerVeinSelector source)
        {
            if (_instance != null && _instance.active && ReferenceEquals(_instance._source, source))
            {
                _instance.Close();
            }
        }

        private void BuildViewport(RectTransform root)
        {
            GameObject viewportObject = new GameObject(
                "miner-vein-picker-viewport",
                typeof(RectTransform),
                typeof(Image),
                typeof(RectMask2D),
                typeof(ScrollRect));
            viewportObject.layer = root.gameObject.layer;
            _viewportRect = viewportObject.GetComponent<RectTransform>();
            _viewportRect.SetParent(root, false);
            Image viewportImage = viewportObject.GetComponent<Image>();
            viewportImage.sprite = null;
            viewportImage.color = new Color(0f, 0f, 0f, 0.10f);
            viewportImage.raycastTarget = true;

            _scrollRect = viewportObject.GetComponent<ScrollRect>();
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.inertia = false;
            _scrollRect.scrollSensitivity = 24f;

            GameObject contentObject = new GameObject("miner-vein-picker-content", typeof(RectTransform));
            contentObject.layer = root.gameObject.layer;
            _contentRect = contentObject.GetComponent<RectTransform>();
            _contentRect.SetParent(_viewportRect, false);
            _scrollRect.viewport = _viewportRect;
            _scrollRect.content = _contentRect;
            _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }

        private void BuildScrollbar(RectTransform root)
        {
            // 滚动条常驻，仅在超过可见行数时激活。
            GameObject scrollbarObject = new GameObject(
                "miner-vein-picker-scrollbar",
                typeof(RectTransform),
                typeof(Image),
                typeof(Scrollbar));
            scrollbarObject.layer = root.gameObject.layer;
            _scrollbarRect = scrollbarObject.GetComponent<RectTransform>();
            _scrollbarRect.SetParent(root, false);
            Image trackImage = scrollbarObject.GetComponent<Image>();
            trackImage.sprite = null;
            // 与游戏原版竖向列表滚动条一致：黑色半透明轨道、原版淡青滑块与 ColorTint 状态色。
            trackImage.color = new Color(0f, 0f, 0f, 0.769f);
            trackImage.raycastTarget = true;
            _scrollbar = scrollbarObject.GetComponent<Scrollbar>();
            _scrollbar.transition = Selectable.Transition.ColorTint;
            _scrollbar.colors = new ColorBlock
            {
                normalColor = new Color(1f, 1f, 1f, 1f),
                highlightedColor = new Color(0.961f, 0.961f, 0.961f, 1f),
                pressedColor = new Color(0.784f, 0.784f, 0.784f, 1f),
                selectedColor = new Color(0.961f, 0.961f, 0.961f, 1f),
                disabledColor = new Color(0.784f, 0.784f, 0.784f, 0.502f),
                colorMultiplier = 1f,
                fadeDuration = 0.1f
            };
            _scrollbar.direction = Scrollbar.Direction.BottomToTop;
            _scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

            GameObject slidingAreaObject = new GameObject("Sliding Area", typeof(RectTransform));
            slidingAreaObject.layer = root.gameObject.layer;
            RectTransform slidingArea = slidingAreaObject.GetComponent<RectTransform>();
            slidingArea.SetParent(_scrollbarRect, false);
            slidingArea.anchorMin = Vector2.zero;
            slidingArea.anchorMax = Vector2.one;
            slidingArea.offsetMin = new Vector2(1f, 1f);
            slidingArea.offsetMax = new Vector2(-1f, -1f);

            GameObject handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleObject.layer = root.gameObject.layer;
            RectTransform handleRect = handleObject.GetComponent<RectTransform>();
            handleRect.SetParent(slidingArea, false);
            handleRect.anchorMin = Vector2.zero;
            handleRect.anchorMax = Vector2.one;
            handleRect.offsetMin = Vector2.zero;
            handleRect.offsetMax = Vector2.zero;
            Image handleImage = handleObject.GetComponent<Image>();
            handleImage.sprite = null;
            handleImage.color = new Color(0.656f, 0.915f, 1f, 1f);
            handleImage.raycastTarget = true;
            _scrollbar.handleRect = handleRect;
            _scrollbar.targetGraphic = handleImage;
            _scrollbar.size = 0.5f;
            _scrollbar.value = 1f;
            _scrollbar.onValueChanged.AddListener(OnScrollbarValueChanged);
            scrollbarObject.SetActive(false);
        }

        private void OnScrollbarValueChanged(float value)
        {
            if (_scrollRect != null && _scrollRect.vertical)
            {
                _scrollRect.verticalNormalizedPosition = value;
            }
        }

        internal void OpenFor(MinerVeinSelector source, PlanetFactory factory, int minerId, RectTransform anchor,
            int[] counts, int waterItemId, MinerUiAssets assets)
        {
            // 已打开时先关闭旧目标，确保再次执行 _OnOpen 布局，且旧按钮不会改绑新矿机。
            if (active)
            {
                Close();
            }
            _source = source;
            _factory = factory;
            _minerId = minerId;
            _entityId = factory.factorySystem.minerPool[minerId].entityId;
            _anchor = anchor;
            _waterItemId = waterItemId;
            RebuildItems(counts, assets);
            if (_itemObjects.Count == 0)
            {
                ClearTarget();
                UIRealtimeTip.Popup(Localization.Translate("选矿界面创建失败"), false, 0);
                return;
            }
            Open();
        }

        private void ClearTarget()
        {
            _source = null;
            _factory = null;
            _anchor = null;
            _minerId = _entityId = _waterItemId = 0;
        }

        public override void _OnClose()
        {
            ClearTarget();
            base._OnClose();
        }

        public override void _OnOpen()
        {
            base._OnOpen();
            LayoutGridAndPosition();
        }

        private void RebuildItems(int[] counts, MinerUiAssets assets)
        {
            for (int i = 0; i < _itemObjects.Count; i++)
            {
                GameObject old = _itemObjects[i];
                if (old != null)
                {
                    old.SetActive(false);
                    UnityEngine.Object.Destroy(old);
                }
            }
            _itemObjects.Clear();

            for (int type = 1; type < counts.Length; type++)
            {
                if (counts[type] > 0)
                {
                    AddItem(CreateItem(assets, (EVeinType)type, counts[type]));
                }
            }

            // 水或硫酸排在所有矿种之后，不显示矿脉数量。
            if (_waterItemId > 0)
            {
                AddItem(CreateItem(assets, null, 0));
            }
        }

        private void AddItem(GameObject item)
        {
            if (item != null)
            {
                _itemObjects.Add(item);
            }
        }

        // null 表示星球液体，不占用任何矿种枚举值。两类格子共用圆底与事件绑定。
        private GameObject CreateItem(MinerUiAssets assets, EVeinType? veinType, int count)
        {
            GameObject item = null;
            try
            {
                item = MinerUiAssets.CreateBackdrop(assets.Empty, _contentRect);
                item.name = veinType.HasValue ? ItemPrefix + veinType.Value.ToString() : ItemPrefix + "Water";
                item.SetActive(true);
                RectTransform rect = item.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(CellSize, CellSize);
                rect.localScale = Vector3.one;
                rect.localRotation = Quaternion.identity;

                Image background = item.GetComponent<Image>();
                background.raycastTarget = true;
                Transform borderTransform = item.transform.Find("border");
                Image border = borderTransform != null ? borderTransform.GetComponent<Image>() : null;
                Color normalBackground = background.color;
                Color normalBorder = border != null ? border.color : Color.clear;
                MinerVeinHoverTarget hoverTarget = item.AddComponent<MinerVeinHoverTarget>();
                hoverTarget.Initialize(
                    () => OnItemClick(veinType),
                    hovered => ApplyItemHover(item, background, border, normalBackground, normalBorder, hovered));

                Sprite sprite = veinType.HasValue
                    ? LDB.veins.Select((int)veinType.Value)?.iconSprite
                    : LDB.items.Select(_waterItemId)?.iconSprite;
                if (sprite != null)
                {
                    SetIconSprite(CreateIcon(item, rect), sprite);
                }
                else
                {
                    assets.CreateQuestionMark(rect, IconSize);
                }
                if (veinType.HasValue)
                {
                    AddCountText(assets, rect, count);
                }
                return item;
            }
            catch (Exception ex)
            {
                if (item != null)
                {
                    item.SetActive(false);
                    UnityEngine.Object.Destroy(item);
                }
                string message = veinType.HasValue
                    ? "创建矿脉九宫格按钮失败(" + veinType.Value + "): "
                    : "创建抽水九宫格按钮失败: ";
                ConvenienceOptimizationPlugin.LogError(message + ex);
                return null;
            }
        }

        private static Image CreateIcon(GameObject item, RectTransform rect)
        {
            GameObject iconObject = new GameObject("icon", typeof(RectTransform), typeof(Image));
            iconObject.layer = item.layer;
            RectTransform iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.SetParent(rect, false);
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(0f, 2f);
            iconRect.sizeDelta = new Vector2(IconSize, IconSize);
            return iconObject.GetComponent<Image>();
        }

        private static void SetIconSprite(Image iconImage, Sprite sprite)
        {
            iconImage.sprite = sprite;
            iconImage.color = Color.white;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
        }

        private static void ApplyItemHover(GameObject item, Image background, Image border,
            Color normalBackground, Color normalBorder, bool hovered)
        {
            if (item == null || background == null)
            {
                return;
            }
            background.color = hovered ? MinerVeinHoverStyle.Background : normalBackground;
            if (border != null)
            {
                border.color = hovered ? MinerVeinHoverStyle.Border : normalBorder;
            }
        }

        private static void AddCountText(MinerUiAssets assets, RectTransform cell, int count)
        {
            GameObject countObject = assets.CreateCount(cell);
            countObject.name = "count";
            countObject.SetActive(true);
            RectTransform countRect = countObject.GetComponent<RectTransform>();
            countRect.anchorMin = new Vector2(1f, 0f);
            countRect.anchorMax = new Vector2(1f, 0f);
            countRect.pivot = new Vector2(1f, 0f);
            countRect.anchoredPosition = new Vector2(-5f, 3f);
            countRect.sizeDelta = new Vector2(36f, 18f);
            Text countText = countObject.GetComponent<Text>();
            countText.text = count.ToString(CultureInfo.CurrentCulture);
            countText.fontSize = 12;
            countText.alignment = TextAnchor.LowerRight;
            countText.color = new Color(0.382f, 0.846f, 1f, 0.85f);
            countText.horizontalOverflow = HorizontalWrapMode.Overflow;
            countText.verticalOverflow = VerticalWrapMode.Overflow;
            countText.raycastTarget = false;
        }

        private void LayoutGridAndPosition()
        {
            if (_itemObjects.Count == 0 || _viewportRect == null || _contentRect == null
                || _scrollRect == null || _scrollbar == null)
            {
                return;
            }
            RectTransform root = GetComponent<RectTransform>();
            if (root == null)
            {
                return;
            }

            int rows = (_itemObjects.Count + Columns - 1) / Columns;
            bool scrollable = rows > VisibleRows;
            int visibleRows = Mathf.Min(rows, VisibleRows);
            float gridWidth = Columns * CellSize + (Columns - 1) * CellGap;
            float gridHeight = visibleRows * CellSize + (visibleRows - 1) * CellGap;
            float viewportWidth = gridWidth + ViewportPadding * 2f;
            float viewportHeight = gridHeight + ViewportPadding * 2f;
            float contentHeight = rows * CellSize + (rows - 1) * CellGap + ViewportPadding * 2f;
            float windowWidth = viewportWidth + SidePadding * 2f + (scrollable ? ScrollbarGap + ScrollbarWidth : 0f);
            float windowHeight = TitleHeight + TopPadding + viewportHeight + BottomPadding;

            root.sizeDelta = new Vector2(windowWidth, windowHeight);
            _viewportRect.anchorMin = new Vector2(0f, 1f);
            _viewportRect.anchorMax = new Vector2(0f, 1f);
            _viewportRect.pivot = new Vector2(0f, 1f);
            _viewportRect.anchoredPosition = new Vector2(SidePadding, 0f - TitleHeight - TopPadding);
            _viewportRect.sizeDelta = new Vector2(viewportWidth, viewportHeight);

            _contentRect.anchorMin = new Vector2(0f, 1f);
            _contentRect.anchorMax = new Vector2(1f, 1f);
            _contentRect.pivot = new Vector2(0.5f, 1f);
            _contentRect.anchoredPosition = Vector2.zero;
            _contentRect.sizeDelta = new Vector2(0f, contentHeight);

            PositionItems();
            ConfigureScrolling(scrollable, viewportWidth, viewportHeight, contentHeight);
            PositionWindow(root);
        }

        private void PositionItems()
        {
            for (int i = 0; i < _itemObjects.Count; i++)
            {
                GameObject item = _itemObjects[i];
                if (item == null)
                {
                    continue;
                }
                int row = i / Columns;
                int column = i % Columns;
                RectTransform rect = item.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(
                    ViewportPadding + column * (CellSize + CellGap) + CellSize * 0.5f,
                    0f - ViewportPadding - row * (CellSize + CellGap) - CellSize * 0.5f);
            }
        }

        private void ConfigureScrolling(bool scrollable, float viewportWidth, float viewportHeight, float contentHeight)
        {
            _scrollRect.vertical = scrollable;
            _scrollRect.enabled = scrollable;
            _scrollRect.verticalScrollbar = scrollable ? _scrollbar : null;
            _scrollbar.gameObject.SetActive(scrollable);
            if (scrollable)
            {
                _scrollbarRect.anchorMin = new Vector2(0f, 1f);
                _scrollbarRect.anchorMax = new Vector2(0f, 1f);
                _scrollbarRect.pivot = new Vector2(0f, 1f);
                _scrollbarRect.anchoredPosition = new Vector2(SidePadding + viewportWidth + ScrollbarGap, 0f - TitleHeight - TopPadding);
                _scrollbarRect.sizeDelta = new Vector2(ScrollbarWidth, viewportHeight);
                _scrollbar.size = Mathf.Clamp01(viewportHeight / contentHeight);
                _scrollbar.value = 1f;
            }
            _scrollRect.StopMovement();
            if (scrollable)
            {
                Canvas.ForceUpdateCanvases();
                _scrollRect.verticalNormalizedPosition = 1f;
                _scrollbar.value = 1f;
            }
        }

        private void PositionWindow(RectTransform root)
        {
            // 用户确认：弹窗中心正对触发的齿轮/有矿圆框；只在每次打开时定位一次。
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            if (_anchor != null)
            {
                root.position = _anchor.TransformPoint(_anchor.rect.center);
            }
            else
            {
                root.anchoredPosition = Vector2.zero;
            }
        }

        private void OnItemClick(EVeinType? veinType)
        {
            try
            {
                if (!IsSourceStillValid())
                {
                    Close();
                    return;
                }
                bool changed = veinType.HasValue
                    ? MinerVeinReconfigFeature.TryChangeMinerVeinType(_factory, _minerId, veinType.Value)
                    : MinerVeinReconfigFeature.TryChangeMinerToWater(_factory, _minerId);
                if (!changed)
                {
                    ShowSelectionFailure(veinType.HasValue
                        ? "设置失败：当前星球没有该矿脉或矿机已失效"
                        : "设置失败：当前星球没有可采集的液体或矿机已失效");
                    return;
                }

                ShowSelectionSuccess(veinType);
                MinerVeinPanelButtons.RefreshOpenMinerWindow(_factory, _minerId);
                Close();
            }
            catch (Exception ex)
            {
                string message = veinType.HasValue ? "点击矿脉九宫格选矿失败: " : "点击抽水九宫格失败: ";
                ConvenienceOptimizationPlugin.LogError(message + ex);
            }
        }

        private void ShowSelectionSuccess(EVeinType? veinType)
        {
            const string format = "已将采矿目标设为：{0}";
            if (veinType.HasValue)
            {
                ShowTargetTip(Localization.Translate(format), PlanetResources.GetVeinTypeName(veinType.Value));
                return;
            }

            ItemProto itemProto = _waterItemId > 0 ? LDB.items.Select(_waterItemId) : null;
            string liquidName = itemProto != null && !string.IsNullOrEmpty(itemProto.name) ? itemProto.name : "水";
            ShowTargetTip(Localization.Translate(format), liquidName);
        }

        private static void ShowTargetTip(string format, string targetName)
        {
            UIRealtimeTip.Popup(string.Format(CultureInfo.CurrentCulture, format, targetName), false, 0);
        }

        private void ShowSelectionFailure(string message)
        {
            UIRealtimeTip.Popup(Localization.Translate(message), false, 0);
            if (!MinerVeinReconfigFeature.CanConfigureMiner(_factory, _minerId))
            {
                Close();
            }
        }

        public override void _OnUpdate()
        {
            base._OnUpdate();
            if (!IsSourceStillValid())
            {
                Close();
                return;
            }
            if (VFInput.escape && !VFInput.inputing)
            {
                VFInput.UseEscape();
                Close();
            }
        }

        private bool IsSourceStillValid()
        {
            return active && _source != null && _source.IsCurrentTarget(_factory, _minerId, _entityId, _anchor);
        }
    }
}
