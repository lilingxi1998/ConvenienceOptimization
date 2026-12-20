using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ConvenienceOptimization
{
    // 每次按需查找，不跨 UI 重建或存档切换缓存 Unity 对象。
    internal static class MinerUiSources
    {
        internal static UIAssemblerWindow GetAssemblerWindow()
        {
            UIRoot root = UIRoot.instance;
            return root != null && root.uiGame != null ? root.uiGame.assemblerWindow : null;
        }

        internal static UIMinerWindow GetMinerWindow()
        {
            UIRoot root = UIRoot.instance;
            return root != null && root.uiGame != null ? root.uiGame.minerWindow : null;
        }
    }

    // 矿机面板的矿种位入口。优先使用原版制造台素材：
    // 空矿机显示“未选配方”的齿轮圆圈；有矿时仅在原矿种图下垫一个有边框的圆形底。
    // 不修改原版 veinGroup / veinIcon / veinAmountText，也不触碰左侧产物按钮。
    internal sealed class MinerVeinSelector : MonoBehaviour
    {
        private const int ModeHidden = 0;
        private const int ModeEmpty = 1;
        private const int ModeSelected = 2;

        // 制造台原版圆底 64、齿轮 50；矿机矿种图本身是 60，因此统一放大 1.25 倍。
        // 三个尺寸可独立调整；圆底略大于矿种图，才能看出“已选矿”的圆框。
        private const float VisualScale = 1.25f;
        private const float EmptyBackdropSize = 64f * VisualScale;
        private const float GearSize = 50f * VisualScale;
        private const float SelectedBackdropSize = 64f * VisualScale;
        private const float HitSize = SelectedBackdropSize;

        private const string RootName = "convenience-optimization-vein-selector";
        private const string EmptyBackdropName = RootName + "-empty-backdrop";
        private const string GearName = RootName + "-gear";
        private const string SelectedBackdropName = RootName + "-selected-backdrop";
        private const string HitLayerName = RootName + "-hit";

        private UIMinerWindow _minerWindow;
        private UIVeinCollectorPanel _veinCollectorPanel;
        private RectTransform _veinGroup;
        private RectTransform _root;
        private GameObject _emptyBackdrop;
        private GameObject _gear;
        private GameObject _selectedBackdrop;
        private Image _emptyBackground;
        private Image _emptyBorder;
        private Image _selectedBorder;
        private Image _selectedBackground;
        private Color _emptyBackgroundNormalColor = Color.white;
        private Color _emptyBorderNormalColor = Color.white;
        private Color _selectedBorderNormalColor = Color.white;
        private Color _selectedBackgroundNormalColor = Color.white;
        private bool _hovered;
        private MinerUiAssets _assets;
        private int _mode = -1;

        internal void OnPanelOpen(MonoBehaviour owner, RectTransform veinGroup)
        {
            _minerWindow = owner as UIMinerWindow;
            _veinCollectorPanel = owner as UIVeinCollectorPanel;
            var assets = new MinerUiAssets(owner);
            bool reuse = _root != null && _veinGroup == veinGroup && assets.SameEntrance(_assets);
            _assets = assets;
            _veinGroup = veinGroup;
            if (!reuse)
            {
                Build();
            }
        }

        internal void RefreshNow()
        {
            if (_veinGroup == null || _root == null)
            {
                return;
            }
            GetTarget(out PlanetFactory factory, out int minerId);
            if (_minerWindow != null)
            {
                MinerOilPatch.RefreshDisplay(factory, minerId, _minerWindow.veinAmountText, _minerWindow.speedText);
            }
            else if (_veinCollectorPanel != null)
            {
                MinerOilPatch.RefreshDisplay(factory, minerId, _veinCollectorPanel.veinAmountText, _veinCollectorPanel.speedText);
            }
            if (!MinerVeinReconfigFeature.CanConfigureMiner(factory, minerId))
            {
                ApplyMode(ModeHidden);
                return;
            }
            ref readonly MinerComponent miner = ref factory.factorySystem.minerPool[minerId];
            // 抽水状态（由矿机转换来的 EMinerType.Water）同样视为“已选”：原版 Water 面板会显示液体图标，
            // 这里在图标下垫与有矿时相同的圆形底框；其余空矿机保持齿轮圆圈。
            bool selected = miner.veinCount > 0 || miner.type == EMinerType.Water;
            ApplyMode(selected ? ModeSelected : ModeEmpty);
        }

        private void GetTarget(out PlanetFactory factory, out int minerId)
        {
            if (_minerWindow != null)
            {
                factory = _minerWindow.factory;
                minerId = _minerWindow.minerId;
            }
            else if (_veinCollectorPanel != null)
            {
                factory = _veinCollectorPanel.factory;
                minerId = _veinCollectorPanel.minerId;
            }
            else
            {
                factory = null;
                minerId = 0;
            }
        }

        private void ClearRoot()
        {
            if (_root != null)
            {
                _root.gameObject.SetActive(false);
                Destroy(_root.gameObject);
            }
            _root = null;
            _emptyBackdrop = _gear = _selectedBackdrop = null;
            _emptyBackground = _emptyBorder = _selectedBackground = _selectedBorder = null;
            _hovered = false;
            _mode = ModeHidden;
        }

        private void Build()
        {
            ClearRoot();
            RectTransform parent = _veinGroup.parent as RectTransform;
            if (parent == null)
            {
                return;
            }
            try
            {
                BuildRoot(parent);
                BuildEmptyBackdrop();
                BuildSelectedBackdrop();
                BuildHitLayer();
            }
            catch
            {
                ClearRoot();
                throw;
            }
        }

        private void BuildRoot(RectTransform parent)
        {
            GameObject rootObject = new GameObject(RootName, typeof(RectTransform));
            rootObject.SetActive(false);
            _root = rootObject.GetComponent<RectTransform>();
            _root.gameObject.layer = _veinGroup.gameObject.layer;
            _root.SetParent(parent, false);
            CopyRect(_veinGroup, _root);
            // 必须在原 veinGroup 之前：有矿时原矿种图绘制在上层，圆底只作为下层衬底。
            _root.SetSiblingIndex(_veinGroup.GetSiblingIndex());
        }

        private void BuildEmptyBackdrop()
        {
            _emptyBackdrop = MinerUiAssets.CreateBackdrop(_assets.Empty, _root);
            _emptyBackdrop.name = EmptyBackdropName;
            PrepareBackdrop(_emptyBackdrop, EmptyBackdropSize);
            _emptyBackground = _emptyBackdrop.GetComponent<Image>();
            if (_emptyBackground != null)
            {
                _emptyBackgroundNormalColor = _emptyBackground.color;
            }

            // 与九宫格一致：显示图（齿轮）作为圆底子节点，圆底、边框、显示图属于同一视觉项。
            _gear = _assets.Gear != null
                ? UnityEngine.Object.Instantiate(_assets.Gear.gameObject, _emptyBackdrop.transform, false)
                : _assets.CreateQuestionMark(_emptyBackdrop.transform, GearSize);
            _gear.name = GearName;
            NormalizeCentered(_gear.GetComponent<RectTransform>(), GearSize);
            Image gearImage = _gear.GetComponent<Image>();
            if (gearImage != null)
            {
                gearImage.raycastTarget = false;
            }
            // 视觉齿轮不再自行处理指针事件，由上层统一点击层驱动悬停/点击反馈。
            Button legacyGearButton = _gear.GetComponent<Button>();
            if (legacyGearButton != null)
            {
                legacyGearButton.enabled = false;
            }
            UIButton legacyUiButton = _gear.GetComponent<UIButton>();
            if (legacyUiButton != null)
            {
                legacyUiButton.enabled = false;
            }
            _emptyBorder = FindBorderImage(_emptyBackdrop);
            if (_emptyBorder != null)
            {
                _emptyBorderNormalColor = _emptyBorder.color;
            }
        }

        private void BuildSelectedBackdrop()
        {
            _selectedBackdrop = MinerUiAssets.CreateBackdrop(_assets.Selected, _root);
            _selectedBackdrop.name = SelectedBackdropName;
            PrepareBackdrop(_selectedBackdrop, SelectedBackdropSize);
            // produce 的圆底还挂着产物图标、数量文字和进度环；矿机只借用它的深色圆底与圆框。
            for (int i = _selectedBackdrop.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = _selectedBackdrop.transform.GetChild(i);
                if (child.name == "border")
                {
                    continue;
                }
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            _selectedBackground = _selectedBackdrop.GetComponent<Image>();
            _selectedBorder = FindBorderImage(_selectedBackdrop);
            if (_selectedBackground != null)
            {
                _selectedBackgroundNormalColor = _selectedBackground.color;
            }
            if (_selectedBorder != null)
            {
                _selectedBorderNormalColor = _selectedBorder.color;
            }
            // produce 的圆底带 EventTrigger，克隆后去掉它，避免触发原制造台的回调。
            EventTrigger[] triggers = _selectedBackdrop.GetComponentsInChildren<EventTrigger>(true);
            for (int i = 0; i < triggers.Length; i++)
            {
                triggers[i].enabled = false;
                UnityEngine.Object.Destroy(triggers[i]);
            }
        }

        private void BuildHitLayer()
        {
            // 空矿/有矿共用的透明点击与悬停层：覆盖整个圆框，原矿种图 raycastTarget=false。
            var hitLayer = new GameObject(HitLayerName, typeof(RectTransform), typeof(Image));
            hitLayer.layer = _veinGroup.gameObject.layer;
            RectTransform hitRect = hitLayer.GetComponent<RectTransform>();
            hitRect.SetParent(_root, false);
            NormalizeCentered(hitRect, HitSize);
            Image hitImage = hitLayer.GetComponent<Image>();
            hitImage.sprite = null;
            // 完全 alpha=0 的 Image 会被 CanvasRenderer 剔除而无法命中 GraphicRaycaster；
            // 保留 1/255 的不透明度，肉眼不可见但可接收鼠标点击。
            hitImage.color = new Color(0f, 0f, 0f, 1f / 255f);
            hitImage.raycastTarget = true;
            MinerVeinHoverTarget hoverTarget = hitLayer.AddComponent<MinerVeinHoverTarget>();
            hoverTarget.Initialize(OnSelectorClick, OnHoverChanged);
        }

        private void ApplyMode(int mode)
        {
            if (_root == null || mode == _mode)
            {
                return;
            }
            // 仅在模式改变时复位悬停，避免每帧刷新覆盖高亮。
            if (_hovered)
            {
                OnHoverChanged(false);
            }
            _mode = mode;
            if (mode == ModeHidden)
            {
                if (_root.gameObject.activeSelf)
                {
                    _root.gameObject.SetActive(false);
                }
                return;
            }
            bool empty = mode == ModeEmpty;
            _emptyBackdrop.SetActive(empty);
            _gear.SetActive(empty);
            _selectedBackdrop.SetActive(!empty);
            if (!_root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(true);
            }
        }

        private void OnSelectorClick()
        {
            GetTarget(out PlanetFactory factory, out int minerId);
            MinerVeinPanelButtons.OpenPicker(this, factory, minerId, _root, _assets);
        }

        private void OnDisable()
        {
            MinerVeinPickerWindow.CloseFor(this);
        }

        internal bool IsCurrentTarget(PlanetFactory factory, int minerId, int entityId, RectTransform anchor)
        {
            bool panelOpen = _minerWindow != null ? _minerWindow.active : _veinCollectorPanel != null && _veinCollectorPanel.active;
            if (!panelOpen || anchor == null || anchor != _root || !anchor.gameObject.activeInHierarchy)
            {
                return false;
            }
            GetTarget(out PlanetFactory current, out int currentId);
            return ReferenceEquals(current, factory) && currentId == minerId && entityId > 0
                && MinerVeinReconfigFeature.CanConfigureMiner(factory, minerId)
                && factory.factorySystem.minerPool[minerId].entityId == entityId
                && factory.entityPool != null && entityId < factory.entityPool.Length
                && factory.entityPool[entityId].id == entityId && factory.entityPool[entityId].minerId == minerId;
        }

        private void OnHoverChanged(bool hovered)
        {
            _hovered = hovered;
            ApplyHoverVisual();
        }

        private void ApplyHoverVisual()
        {
            if (_mode == ModeHidden || _veinGroup == null)
            {
                return;
            }
            bool empty = _mode == ModeEmpty;
            Image background = empty ? _emptyBackground : _selectedBackground;
            Image border = empty ? _emptyBorder : _selectedBorder;
            if (background != null)
            {
                background.color = _hovered ? MinerVeinHoverStyle.Background
                    : (empty ? _emptyBackgroundNormalColor : _selectedBackgroundNormalColor);
            }
            if (border != null)
            {
                border.color = _hovered ? MinerVeinHoverStyle.Border
                    : (empty ? _emptyBorderNormalColor : _selectedBorderNormalColor);
            }
        }

        private static Image FindBorderImage(GameObject go)
        {
            if (go == null)
            {
                return null;
            }
            Transform border = go.transform.Find("border");
            return border != null ? border.GetComponent<Image>() : null;
        }

        private static void PrepareBackdrop(GameObject go, float diameter)
        {
            NormalizeCentered(go.GetComponent<RectTransform>(), diameter);
            Image[] images = go.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                images[i].raycastTarget = false;
            }
        }

        private static void NormalizeCentered(RectTransform rect, float size)
        {
            if (rect == null)
            {
                return;
            }
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(size, size);
            rect.localScale = Vector3.one;
        }

        private static void CopyRect(RectTransform source, RectTransform destination)
        {
            destination.anchorMin = source.anchorMin;
            destination.anchorMax = source.anchorMax;
            destination.pivot = source.pivot;
            destination.anchoredPosition = source.anchoredPosition;
            destination.sizeDelta = source.sizeDelta;
            destination.localPosition = source.localPosition;
            destination.localRotation = Quaternion.identity;
            destination.localScale = Vector3.one;
        }
    }

    internal static class MinerVeinPanelButtons
    {
        private static readonly MethodInfo MinerWindowOnMinerIdChange = typeof(UIMinerWindow).GetMethod(
            "OnMinerIdChange",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
        private static bool _windowRefreshErrorLogged;
        internal static bool HasMinerChangeMethod => MinerWindowOnMinerIdChange != null;

        static MinerVeinPanelButtons()
        {
            if (MinerWindowOnMinerIdChange == null)
            {
                ConvenienceOptimizationPlugin.LogWarning(
                    "未找到 UIMinerWindow.OnMinerIdChange()，选矿后无法主动刷新普通矿机面板。");
            }
        }

        // 两种面板分别计一次。原版 _OnOpen 会先调用 OnMinerIdChange，因此在 Prefix 中重置。
        private static class PanelLog<T> where T : MonoBehaviour
        {
            internal static readonly string Context = "刷新矿机矿种位选择入口失败（" + typeof(T).Name + "）";
            internal static bool RefreshErrorLogged;
        }

        internal static void BeginOpen<T>() where T : MonoBehaviour
        {
            PanelLog<T>.RefreshErrorLogged = false;
        }

        // 原版矿机面板只在 OnMinerIdChange 里按矿机类型切换菜单按钮/矿物枯竭提醒下拉；
        // 面板保持打开时由九宫格改了运行时 type 后，主动调用一次原版刷新，避免控件状态陈旧。
        internal static void RefreshOpenMinerWindow(PlanetFactory factory, int minerId)
        {
            try
            {
                UIMinerWindow window = MinerUiSources.GetMinerWindow();
                if (window == null || !ReferenceEquals(window.factory, factory) || window.minerId != minerId)
                {
                    return;
                }
                MinerWindowOnMinerIdChange?.Invoke(window, null);
            }
            catch (Exception ex)
            {
                ConvenienceOptimizationPlugin.LogErrorOnce(ref _windowRefreshErrorLogged, "选矿后主动刷新普通矿机面板失败", ex);
            }
        }

        internal static void OnOpen<T>(T panel, RectTransform veinGroup) where T : ManualBehaviour
        {
            if (panel == null || !panel.active || veinGroup == null)
            {
                return;
            }
            try
            {
                MinerVeinSelector selector = panel.GetComponent<MinerVeinSelector>();
                if (selector == null)
                {
                    selector = panel.gameObject.AddComponent<MinerVeinSelector>();
                }
                selector.OnPanelOpen(panel, veinGroup);
                Refresh(panel, veinGroup, selector);
            }
            catch (Exception ex)
            {
                ConvenienceOptimizationPlugin.LogError("初始化矿机矿种位选择入口失败: " + ex);
            }
        }

        // 原版 _OnOpen 内部也会调用 OnMinerIdChange。这里绝不创建节点或重新搜索素材。
        internal static void Refresh<T>(T panel, RectTransform veinGroup, MinerVeinSelector selector = null)
            where T : MonoBehaviour
        {
            if (panel == null || veinGroup == null)
            {
                return;
            }
            try
            {
                if (selector == null)
                {
                    selector = panel.GetComponent<MinerVeinSelector>();
                }
                if (selector != null)
                {
                    selector.RefreshNow();
                }
            }
            catch (Exception ex)
            {
                ConvenienceOptimizationPlugin.LogErrorOnce(ref PanelLog<T>.RefreshErrorLogged, PanelLog<T>.Context, ex);
            }
        }

        internal static void OpenPicker(MinerVeinSelector source, PlanetFactory factory, int minerId,
            RectTransform anchor, MinerUiAssets assets)
        {
            try
            {
                if (!MinerVeinReconfigFeature.CanConfigureMiner(factory, minerId))
                {
                    UIRealtimeTip.Popup(Localization.Translate("当前矿机不可设置矿脉"), false, 0);
                    return;
                }
                int[] counts = PlanetResources.CountVeinsByType(factory);
                int waterItemId = PlanetResources.GetWaterItemId(factory);
                if (waterItemId <= 0 && !Array.Exists(counts, count => count > 0))
                {
                    UIRealtimeTip.Popup(Localization.Translate("当前星球没有可采集的矿脉或液体"), false, 0);
                    return;
                }
                MinerVeinPickerWindow window = MinerVeinPickerWindow.GetOrCreate();
                if (window != null)
                {
                    window.OpenFor(source, factory, minerId, anchor, counts, waterItemId, assets);
                }
                else
                {
                    UIRealtimeTip.Popup(Localization.Translate("选矿界面创建失败"), false, 0);
                }
            }
            catch (Exception ex)
            {
                ConvenienceOptimizationPlugin.LogError("打开选择矿脉窗口失败: " + ex);
            }
        }
    }
}
