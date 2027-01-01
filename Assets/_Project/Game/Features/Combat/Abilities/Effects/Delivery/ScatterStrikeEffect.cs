using System;
using System.Collections;
using System.Collections.Generic;
using Dylanng;
using Game.Combat.Abilities.Events;
using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Nhiều điểm nổ quanh người thi triển hoặc lan thành nan quạt ra trước. Mỗi điểm hiện vòng cảnh báo rồi mới ra đòn,
    /// nên người chơi chạy ra là né được. Dùng làm đòn bồi cho boss ở pha cuồng nộ.
    /// </summary>
    [Serializable]
    public class ScatterStrikeEffect : IAbilityEffect
    {
        public enum Pattern
        {
            Ring,
            Fan
        }

        private const float GroundProbeUp = 3f;
        private const float GroundProbeDepth = 8f;

        public Pattern Shape = Pattern.Ring;
        [Tooltip("Ring: số điểm trên vòng. Fan: số nan quạt")]
        [Min(1)] public int Count = 6;
        [Tooltip("Ring: bán kính vòng. Fan: khoảng cách của điểm đầu tiên")]
        public float Distance = 5f;
        [Tooltip("Số lớp nối tiếp ra xa")]
        [Min(1)] public int Steps = 1;
        public float StepSpacing = 2.2f;
        public float StepInterval = 0.18f;
        [Tooltip("Góc mở của nan quạt (độ)")]
        public float FanAngle = 50f;

        [Header("--- Mỗi điểm ---")]
        public float StrikeRadius = 1.6f;
        public float WarnDuration = 0.8f;

        [Tooltip("Chạy tại từng điểm, Point là điểm đó. Dùng AreaEffect gốc Point để gây sát thương")]
        [SerializeReference] public List<IAbilityEffect> StrikeEffects = new List<IAbilityEffect>();

        public void Execute(in AbilityContext context)
        {
            if (context.Caster == null || !context.Caster.TryGetComponent(out MonoBehaviourBase owner) || !owner.isActiveAndEnabled) return;

            owner.StartCoroutine(Run(context));
        }

        private IEnumerator Run(AbilityContext context)
        {
            Transform caster = context.Caster.transform;
            Vector3 origin = caster.position;
            Quaternion heading = Quaternion.Euler(0f, caster.eulerAngles.y, 0f);

            for (int step = 0; step < Steps; step++)
            {
                if (step > 0) yield return new WaitForSeconds(StepInterval);

                for (int i = 0; i < Count; i++)
                {
                    Vector3 direction = heading * Quaternion.Euler(0f, GetAngle(i, step), 0f) * Vector3.forward;
                    Vector3 point = FindGround(origin + direction * (Distance + step * StepSpacing));
                    context.Caster.GetComponent<MonoBehaviourBase>().StartCoroutine(Strike(context, point, direction));
                }
            }
        }

        /// <summary>Lớp sau của vòng tròn xoay lệch nửa bước để khe hở không thẳng hàng.</summary>
        private float GetAngle(int index, int step)
        {
            if (Shape == Pattern.Ring) return 360f * (index + step * 0.5f) / Count;

            return Count == 1 ? 0f : Mathf.Lerp(-FanAngle * 0.5f, FanAngle * 0.5f, (float)index / (Count - 1));
        }

        private IEnumerator Strike(AbilityContext context, Vector3 point, Vector3 direction)
        {
            // Không kèm Ability: vùng cảnh báo luôn là vòng tròn, không theo hình của skill gốc.
            EventBus.Publish(new AbilityTelegraphEvent(context.Caster, null, point, StrikeRadius, WarnDuration, direction));
            yield return new WaitForSeconds(WarnDuration);

            if (context.Caster == null || IsDead(context.Caster)) yield break;

            AbilityContext hit = context.WithHit(null, point);
            foreach (IAbilityEffect effect in StrikeEffects) effect?.Execute(hit);
        }

        private static bool IsDead(GameObject caster) => caster.TryGetComponent(out ITargetable actor) && actor.IsDead;

        private static Vector3 FindGround(Vector3 point)
        {
            RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up * GroundProbeUp, Vector3.down,
                GroundProbeUp + GroundProbeDepth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float nearest = float.MaxValue;
            foreach (RaycastHit hit in hits)
            {
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<ITargetable>() != null) continue;

                nearest = hit.distance;
                point = hit.point;
            }
            return point;
        }
    }
}
