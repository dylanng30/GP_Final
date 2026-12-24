using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>Effect tự chốt điểm đánh ngay lúc bắt đầu cast, ví dụ điểm đáp của cú nhảy đập đất.</summary>
    public interface IAimLockingEffect
    {
        /// <summary>Trả về false nếu effect không cần chốt và giữ điểm ngắm ban đầu.</summary>
        bool TryLockAimPoint(in AbilityContext context, out Vector3 point);
    }
}
