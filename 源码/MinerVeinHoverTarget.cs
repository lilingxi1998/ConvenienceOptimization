using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ConvenienceOptimization
{
    // 矿机矿种位与九宫格共用同一套悬停高亮：只改变圆底填充与外框颜色，不缩放、不改显示图颜色。
    internal static class MinerVeinHoverStyle
    {
        internal static readonly Color Background = new Color(0.24f, 0.46f, 0.60f, 0.68f);
        internal static readonly Color Border = new Color(0.656f, 0.915f, 1f, 0.94f);
    }

    // 矿机矿种位与选矿九宫格共用的指针交互组件。
    // 用自定义指针处理替代 Unity Button/UIButton，确保划过、离开、按下时的反馈完全可控。
    internal sealed class MinerVeinHoverTarget : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerClickHandler
    {
        private Action _onClick;
        private Action<bool> _onHoverChanged;
        private bool _hovered;

        internal void Initialize(Action onClick, Action<bool> onHoverChanged)
        {
            _onClick = onClick;
            _onHoverChanged = onHoverChanged;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            SetHovered(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetHovered(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            // 点击时立即恢复普通外观；随后由 OnPointerClick 执行选矿或打开窗口。
            SetHovered(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            _onClick?.Invoke();
        }

        private void OnDisable()
        {
            // 面板或窗口隐藏时恢复圆底和边框的颜色。
            SetHovered(false);
        }

        private void SetHovered(bool hovered)
        {
            if (_hovered == hovered)
            {
                return;
            }
            _hovered = hovered;
            _onHoverChanged?.Invoke(hovered);
        }
    }
}
