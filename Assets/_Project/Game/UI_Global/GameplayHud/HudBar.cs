using TMPro;
using UnityEngine;

namespace Game.UIs.Hud
{
    /// <summary>Thanh kéo dài theo tỉ lệ, kèm chữ "hiện tại/tối đa". Fill dùng ảnh Sliced nên hai đầu không bị méo.</summary>
    public class HudBar : MonoBehaviour
    {
        [SerializeField] private RectTransform fill;
        [SerializeField] private float fullWidth = 780f;
        [Tooltip("Không co nhỏ hơn hai đầu của ảnh Sliced")]
        [SerializeField] private float minWidth = 24f;
        [SerializeField] private TMP_Text valueText;

        public void SetValue(float current, float max)
        {
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;

            fill.gameObject.SetActive(ratio > 0f);
            fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(minWidth, fullWidth * ratio));

            if (valueText != null) valueText.SetText("{0:0}/{1:0}", Mathf.Ceil(current), max);
        }
    }
}
