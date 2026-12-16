using System;
using Dylanng;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Utilities
{
    [RequireComponent(typeof(Image))]
    public class CustomToggle : UIBase, IPointerClickHandler
    {
        [SerializeField] private Image main;
        [SerializeField] private Sprite offSprite;
        [SerializeField] private Sprite onSprite;
        [Tooltip("Núm trượt, bỏ trống nếu ảnh đã vẽ sẵn núm")]
        [SerializeField] private RectTransform knob;

        private bool _isOn;
        private Action<bool> _switchAction;

        private void OnValidate()
        {
            if (main == null)
            {
                main = GetComponent<Image>();
            }
        }

        public CustomToggle SetIsOn(bool isOn)
        {
            _isOn = isOn;
            main.sprite = _isOn ? onSprite : offSprite;
            if (knob != null)
            {
                // Hai vị trí đối xứng qua tâm nên chỉ cần đổi dấu.
                float offset = Mathf.Abs(knob.anchoredPosition.x);
                knob.anchoredPosition = new Vector2(_isOn ? offset : -offset, knob.anchoredPosition.y);
            }
            return this;
        }

        public CustomToggle SetAction(Action<bool> switchAcion)
        {
            _switchAction = switchAcion;
            return this;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            SetIsOn(!_isOn);
            _switchAction?.Invoke(_isOn);
        }
    }
}