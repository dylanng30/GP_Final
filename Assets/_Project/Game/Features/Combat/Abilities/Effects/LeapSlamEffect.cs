using System;
using System.Collections;
using System.Collections.Generic;
using Dylanng;
using Game.Combat.Domain;
using Game.Gameplay.Controllers;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Nhảy vọt tới điểm ngắm rồi đập xuống đất. Lúc cất nhảy chạy TakeoffEffects tại chỗ đứng,
    /// lúc chạm đất chạy LandingEffects với Point là điểm đáp (dùng AreaEffect gốc Point để đánh vùng).
    /// Trong lúc bay, người thi triển không di chuyển hay hành động được và motor ngừng cộng trọng lực.
    /// </summary>
    [Serializable]
    public class LeapSlamEffect : IAbilityEffect, IAimLockingEffect
    {
        private const float GroundProbeHeight = 4f;
        private const float GroundProbeDepth = 8f;

        [Header("Quỹ đạo")]
        [Tooltip("Khoảng cách nhảy tối đa tính từ chỗ đứng")]
        public float MaxDistance = 6f;
        [Tooltip("Dừng cách mục tiêu (khi có mục tiêu) một đoạn để không đáp trùng lên nó")]
        public float StopShortOfTarget = 1f;
        [Tooltip("Chốt điểm đáp ngay khi bắt đầu cast thay vì bám theo mục tiêu tới lúc cất nhảy. Dùng cho quái để vòng cảnh báo khớp chỗ đáp và né được")]
        public bool LockLandingAtCast = false;
        public float LeapDuration = 0.6f;
        [Tooltip("Độ cao đỉnh quỹ đạo, cộng thêm vào cú bật có sẵn trong animation")]
        public float LeapHeight = 1.5f;
        [Tooltip("Tiến độ theo phương ngang trên thời gian bay")]
        public AnimationCurve HorizontalCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [Tooltip("Giữ khóa hành động thêm một lúc sau khi đáp cho đòn có trọng lượng")]
        public float RecoveryLock = 0.25f;

        [Header("Phản hồi")]
        [Tooltip("Rung camera khi đáp, chỉ khi người thi triển là hero đang điều khiển")]
        public float LandingShake = 0.3f;
        public string LandingSoundKey = "";

        [SerializeReference] public List<IAbilityEffect> TakeoffEffects = new List<IAbilityEffect>();
        [SerializeReference] public List<IAbilityEffect> LandingEffects = new List<IAbilityEffect>();

        public bool TryLockAimPoint(in AbilityContext context, out Vector3 point)
        {
            point = context.Point;
            if (!LockLandingAtCast || context.Caster == null) return false;

            point = ResolveLanding(context, context.Caster.transform.position, GetBodyRadius(context.Caster));
            return true;
        }

        public void Execute(in AbilityContext context)
        {
            if (context.Caster == null) return;

            var owner = context.Caster.GetComponent<MonoBehaviour>();
            if (owner == null || !owner.isActiveAndEnabled) return;

            owner.StartCoroutine(LeapRoutine(context));
        }

        private IEnumerator LeapRoutine(AbilityContext context)
        {
            GameObject caster = context.Caster;
            Transform casterTransform = caster.transform;
            var controller = caster.GetComponent<CharacterController>();
            var hero = caster.GetComponent<HeroInstance>();
            var targetable = caster.GetComponent<ITargetable>();

            Run(TakeoffEffects, context.WithHit(null, casterTransform.position));

            object controlLock = targetable?.Status.AddLock(ControlFlags.CannotMove | ControlFlags.CannotAct);
            caster.GetComponent<IEntityController>()?.StopMove();
            hero?.SetScriptedMotion(true);

            Vector3 start = casterTransform.position;
            Vector3 landing = LockLandingAtCast ? context.Point : ResolveLanding(context, start, GetBodyRadius(caster));
            Vector3 flat = landing - start;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.001f) casterTransform.rotation = Quaternion.LookRotation(flat);

            // Bay theo quỹ đạo tính sẵn, tắt CharacterController để không va vào (rồi trèo lên) quái trên đường bay.
            // Tường và địa hình đã được tính khi chọn điểm đáp.
            bool controllerWasEnabled = controller != null && controller.enabled;
            if (controllerWasEnabled) controller.enabled = false;

            float elapsed = 0f;
            while (elapsed < LeapDuration && caster != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / LeapDuration);

                Vector3 current = Vector3.Lerp(start, landing, HorizontalCurve.Evaluate(t));
                current.y = Mathf.Lerp(start.y, landing.y, t) + Mathf.Sin(t * Mathf.PI) * LeapHeight;
                casterTransform.position = current;
                yield return null;
            }

            if (caster == null) yield break;

            casterTransform.position = landing;
            if (controllerWasEnabled) controller.enabled = true;
            hero?.SetScriptedMotion(false);

            // Chết giữa không trung (đốt, độc): xác rơi xuống nhưng không ra đòn.
            Vector3 impact = casterTransform.position;
            if (targetable == null || !targetable.IsDead)
            {
                Run(LandingEffects, context.WithHit(null, impact));
                PlayLandingFeedback(caster, impact);
            }

            if (RecoveryLock > 0f) yield return new WaitForSeconds(RecoveryLock);
            if (controlLock != null) targetable?.Status.RemoveLock(controlLock);
        }

        private static float GetBodyRadius(GameObject caster)
        {
            return caster.TryGetComponent(out CharacterController controller) ? controller.radius : 0.5f;
        }

        /// <summary>
        /// Điểm đáp: theo hướng ngắm, không quá MaxDistance, dừng trước tường,
        /// rồi lùi dần về phía chỗ đứng cho tới khi không trùng thân một actor nào (kể cả xác).
        /// </summary>
        private Vector3 ResolveLanding(in AbilityContext context, Vector3 start, float bodyRadius)
        {
            GameObject caster = context.Caster;
            Vector3 aim = context.Target != null ? context.Target.transform.position : context.Point;
            Vector3 offset = aim - start;
            offset.y = 0f;

            float distance = offset.magnitude;
            if (context.Target != null) distance = Mathf.Max(0f, distance - StopShortOfTarget);
            distance = Mathf.Min(distance, MaxDistance);

            Vector3 direction = offset.sqrMagnitude > 0.001f ? offset.normalized : caster.transform.forward;
            distance = Mathf.Min(distance, DistanceToObstacle(caster, start, direction, distance, bodyRadius));

            for (float d = distance; d > 0f; d -= LandingStep)
            {
                if (!OverlapsActor(caster, start + direction * d, bodyRadius))
                {
                    distance = d;
                    break;
                }
                distance = 0f;
            }

            Vector3 landing = start + direction * distance;
            landing.y = FindGroundHeight(landing, start.y) + LandingLift;
            return landing;
        }

        private const float LandingStep = 0.25f;
        // Đặt chân cao hơn mặt đất một chút để CharacterController không kẹt vào địa hình khi bật lại.
        private const float LandingLift = 0.05f;
        private const float ActorClearance = 0.6f;
        private const float BodyProbeHeight = 1f;

        /// <summary>Khoảng trống phía trước tới vật cản tĩnh (tường, đá), bỏ qua actor vì actor không chặn cú nhảy.</summary>
        private static float DistanceToObstacle(GameObject caster, Vector3 start, Vector3 direction, float distance, float bodyRadius)
        {
            Vector3 origin = start + Vector3.up * BodyProbeHeight;
            RaycastHit[] hits = Physics.SphereCastAll(origin, bodyRadius * 0.8f, direction, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float free = distance;
            foreach (RaycastHit hit in hits)
            {
                if (hit.distance <= 0f || hit.collider is CharacterController) continue;
                if (hit.collider.transform.IsChildOf(caster.transform)) continue;
                if (hit.collider.GetComponentInParent<ITargetable>() != null) continue;

                free = Mathf.Min(free, Mathf.Max(0f, hit.distance - bodyRadius * 0.5f));
            }
            return free;
        }

        private static bool OverlapsActor(GameObject caster, Vector3 point, float bodyRadius)
        {
            Collider[] colliders = Physics.OverlapSphere(point + Vector3.up * BodyProbeHeight, bodyRadius + ActorClearance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            foreach (Collider candidate in colliders)
            {
                if (candidate.transform.IsChildOf(caster.transform)) continue;
                if (candidate.GetComponentInParent<ITargetable>() != null) return true;
            }
            return false;
        }

        /// <summary>Độ cao mặt đất tại điểm đáp, bỏ qua nhân vật để không đáp lên đầu kẻ địch.</summary>
        private static float FindGroundHeight(Vector3 point, float fallback)
        {
            Vector3 origin = new Vector3(point.x, fallback + GroundProbeHeight, point.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, GroundProbeHeight + GroundProbeDepth,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float best = float.MaxValue;
            float height = fallback;
            foreach (RaycastHit hit in hits)
            {
                if (hit.distance >= best || hit.collider is CharacterController) continue;
                if (hit.collider.GetComponentInParent<ITargetable>() != null) continue;

                best = hit.distance;
                height = hit.point.y;
            }
            return height;
        }

        private static void Run(List<IAbilityEffect> effects, in AbilityContext context)
        {
            if (effects == null) return;
            foreach (IAbilityEffect effect in effects) effect?.Execute(context);
        }

        private void PlayLandingFeedback(GameObject caster, Vector3 impact)
        {
            if (!string.IsNullOrEmpty(LandingSoundKey)) EventBus.Publish(new Events.PlayAudioEvent(LandingSoundKey, impact));
            if (LandingShake <= 0f || CameraController.Instance == null) return;

            var party = ServiceLocator.Get<PartyCombatManager>();
            HeroInstance active = party != null ? party.GetActiveHero() : null;
            if (active != null && active.gameObject == caster) CameraController.Instance.AddShake(LandingShake);
        }
    }
}
