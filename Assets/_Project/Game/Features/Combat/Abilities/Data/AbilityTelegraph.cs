using System;
using UnityEngine;

namespace Game.Combat.Abilities
{
    public enum TelegraphShape
    {
        /// <summary>Vòng tròn tại điểm ngắm, bán kính IndicatorRadius. Chỉ hiện khi IndicatorType là AreaTarget.</summary>
        IndicatorCircle,

        /// <summary>Hình quạt trước mặt người thi triển.</summary>
        Cone,

        /// <summary>Dải thẳng trước mặt người thi triển.</summary>
        Line
    }

    /// <summary>Hình dạng và thời điểm rơi đòn của vùng cảnh báo dưới đất.</summary>
    [Serializable]
    public struct AbilityTelegraph
    {
        public TelegraphShape Shape;

        [Tooltip("Tầm với tính từ người thi triển (Cone, Line)")]
        public float Length;

        [Tooltip("Bề ngang của dải thẳng (Line)")]
        public float Width;

        [Tooltip("Góc mở của hình quạt (Cone)")]
        [Range(0f, 360f)] public float Angle;

        [Tooltip("Từ lúc skill kích hoạt tới lúc đòn chạm đất, ví dụ thời gian bay của cú nhảy")]
        public float ImpactDelay;
    }
}
