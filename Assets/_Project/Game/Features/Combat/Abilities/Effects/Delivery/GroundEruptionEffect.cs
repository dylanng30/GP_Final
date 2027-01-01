using System;
using System.Collections;
using System.Collections.Generic;
using Dylanng;
using Game.Gameplay.Entities;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Vật thể trồi lên từ mặt đất: gai rễ lan thành vòng tròn, cột đá đội dưới chân kẻ địch.
    /// Chỉ lo phần nhìn, sát thương do AreaEffect đặt cạnh nó gây ra.
    /// </summary>
    [Serializable]
    public class GroundEruptionEffect : IAbilityEffect
    {
        private const float GroundProbeUp = 2f;
        private const float GroundProbeDepth = 8f;

        public EffectOrigin Origin = EffectOrigin.Point;
        [Tooltip("Mỗi lần trồi chọn ngẫu nhiên một mẫu")]
        public List<EruptingSpike> Variants = new List<EruptingSpike>();

        [Header("--- Vòng tròn ---")]
        [Min(0)] public int RingCount = 3;
        public float FirstRingRadius = 1.2f;
        public float RingSpacing = 1.3f;
        [Tooltip("Số vật thể trên mỗi mét chu vi vòng")]
        public float DensityPerMeter = 1f;
        [Tooltip("Tốc độ lan từ trong ra ngoài (m/s). 0 là trồi cùng lúc")]
        public float SpreadSpeed = 14f;
        public Vector2 ScaleRange = new Vector2(0.8f, 1.1f);
        [Tooltip("Vòng ngoài cùng nhân thêm hệ số này, dưới 1 là thấp dần ra ngoài")]
        public float OuterScale = 1f;
        [Tooltip("Nghiêng ra ngoài (độ)")]
        public float OutwardLean = 20f;

        [Header("--- Dưới chân mục tiêu ---")]
        [Tooltip("Trồi thêm một vật thể lớn dưới mỗi kẻ địch trong bán kính này. 0 là tắt")]
        public float TargetRadius;
        public float TargetScale = 1.4f;
        [Tooltip("Không có kẻ địch nào thì trồi vật thể lớn ngay tại tâm")]
        public bool CenterWhenEmpty = true;

        public void Execute(in AbilityContext context)
        {
            if (Variants.Count == 0 || context.Caster == null || !context.Caster.TryGetComponent(out MonoBehaviourBase owner)) return;

            Vector3 center = Origin == EffectOrigin.Caster ? context.Caster.transform.position : context.Point;
            if (TargetRadius > 0f) EruptUnderTargets(context, center);
            if (RingCount > 0) owner.StartCoroutine(EruptRings(center));
        }

        private void EruptUnderTargets(in AbilityContext context, Vector3 center)
        {
            var targets = new List<ITargetable>();
            TargetQuery.Collect(center, TargetRadius, TargetQuery.GetEnemyMask(context.Caster), context.Caster.transform, targets);

            foreach (ITargetable target in targets) Spawn(target.Transform.position, RandomYaw(), TargetScale);
            if (targets.Count == 0 && CenterWhenEmpty) Spawn(center, RandomYaw(), TargetScale);
        }

        private IEnumerator EruptRings(Vector3 center)
        {
            for (int ring = 0; ring < RingCount; ring++)
            {
                float radius = FirstRingRadius + ring * RingSpacing;
                if (ring > 0 && SpreadSpeed > 0f) yield return new WaitForSeconds(RingSpacing / SpreadSpeed);

                int count = Mathf.Max(3, Mathf.RoundToInt(2f * Mathf.PI * radius * DensityPerMeter));
                float offset = Random.value * 360f;
                float ringScale = RingCount > 1 ? Mathf.Lerp(1f, OuterScale, (float)ring / (RingCount - 1)) : 1f;

                for (int i = 0; i < count; i++)
                {
                    float angle = offset + 360f * (i + Random.Range(-0.3f, 0.3f)) / count;
                    Quaternion outward = Quaternion.Euler(0f, angle, 0f);
                    Vector3 position = center + outward * Vector3.forward * (radius + Random.Range(-0.25f, 0.25f) * RingSpacing);

                    Quaternion lean = outward * Quaternion.Euler(OutwardLean + Random.Range(-8f, 8f), 0f, 0f);
                    Spawn(position, lean, Random.Range(ScaleRange.x, ScaleRange.y) * ringScale);
                }
            }
        }

        private void Spawn(Vector3 position, Quaternion rotation, float scale)
        {
            EruptingSpike prefab = Variants[Random.Range(0, Variants.Count)];
            if (prefab == null) return;

            Object.Instantiate(prefab, FindGround(position), rotation).Erupt(scale);
        }

        private static Quaternion RandomYaw() => Quaternion.Euler(0f, Random.value * 360f, 0f);

        private static Vector3 FindGround(Vector3 position)
        {
            RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * GroundProbeUp, Vector3.down,
                GroundProbeUp + GroundProbeDepth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float nearest = float.MaxValue;
            foreach (RaycastHit hit in hits)
            {
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<ITargetable>() != null) continue;

                nearest = hit.distance;
                position = hit.point;
            }
            return position;
        }
    }
}
