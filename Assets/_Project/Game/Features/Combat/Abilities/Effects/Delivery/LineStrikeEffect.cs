using System;
using System.Collections.Generic;
using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Đòn đâm thẳng: đánh mọi kẻ địch trong dải chữ nhật trước mặt người thi triển,
    /// mỗi mục tiêu một lần. Hướng lấy theo mặt người thi triển lúc ra đòn.
    /// </summary>
    [Serializable]
    public class LineStrikeEffect : IAbilityEffect
    {
        public float Length = 5f;
        public float Width = 2f;

        [SerializeReference] public List<IAbilityEffect> HitEffects = new List<IAbilityEffect>();

        public void Execute(in AbilityContext context)
        {
            GameObject caster = context.Caster;
            if (caster == null) return;

            Transform origin = caster.transform;
            Vector3 forward = origin.forward;
            forward.y = 0f;
            forward.Normalize();

            var targets = new List<ITargetable>();
            float reach = Mathf.Sqrt(Length * Length + Width * Width * 0.25f);
            TargetQuery.Collect(origin.position, reach, TargetQuery.GetEnemyMask(caster), origin, targets);

            foreach (ITargetable target in targets)
            {
                Vector3 position = target.Transform.position;
                if (!IsInsideLine(origin.position, forward, position)) continue;

                AbilityContext hit = context.WithHit(target.Transform.gameObject, position);
                foreach (IAbilityEffect effect in HitEffects) effect?.Execute(hit);
            }
        }

        private bool IsInsideLine(Vector3 origin, Vector3 forward, Vector3 point)
        {
            Vector3 offset = point - origin;
            offset.y = 0f;

            float along = Vector3.Dot(offset, forward);
            float across = Vector3.Cross(forward, offset).magnitude;
            return along >= 0f && along <= Length && across <= Width * 0.5f;
        }
    }
}
