using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Sóng xung kích quét trên mặt đất từ chỗ ra đòn: ArcAngle 360 là vòng tròn, nhỏ hơn là hình quạt.
    /// Chỉ là hình ảnh, sát thương do AreaEffect hoặc LineStrikeEffect đi kèm gây ra.
    /// </summary>
    [Serializable]
    public class ShockwaveVisualEffect : IAbilityEffect
    {
        public ConeWaveVisual VisualPrefab;
        public EffectOrigin Origin = EffectOrigin.Caster;
        public float Range = 5f;
        [Range(5f, 360f)] public float ArcAngle = 360f;
        public float Speed = 18f;

        public void Execute(in AbilityContext context)
        {
            if (VisualPrefab == null || context.Caster == null) return;

            Vector3 origin = Origin == EffectOrigin.Caster ? context.Caster.transform.position : context.Point;
            Object.Instantiate(VisualPrefab).Play(origin, context.Caster.transform.forward, Range, ArcAngle, Speed);
        }
    }
}
