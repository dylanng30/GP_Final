using System.Collections.Generic;
using Dylanng;
using Game.Combat.Domain;
using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Điều khiển các vòng gai của BrambleWaveEffect. Mỗi vòng ứng với một xương của model,
    /// nên các vòng lăn, dừng và quấn mục tiêu độc lập với nhau.
    /// </summary>
    public sealed class BrambleWave : MonoBehaviour
    {
        private const float GroundProbeUp = 1.5f;
        private const float GroundProbeDepth = 6f;
        private const float GroundFollowSpeed = 14f;
        private const int GroundBufferSize = 16;

        private enum BrambleState
        {
            Rolling,
            Wrapping,
            Withering,
            Gone
        }

        private sealed class Bramble
        {
            public Transform Bone;
            public Vector3 BaseScale;
            public Quaternion BaseRotation;
            public Vector3 GroundPoint;
            public float Travelled;
            public float RollAngle;
            public BrambleState State;
            public float StateTime;

            public ITargetable Target;
            public Vector3 WrapFrom;
            public Quaternion WrapFromRotation;
            public float WrapScale;
            public float ScaleAtWither;
            public float CurrentScale;
        }

        private static readonly RaycastHit[] GroundBuffer = new RaycastHit[GroundBufferSize];

        [Tooltip("Xương của từng vòng gai, xếp từ trái sang phải")]
        [SerializeField] private Transform[] brambleBones;
        [Tooltip("Bán kính ngoài của vòng gai trong thế giới, dùng để lăn không trượt")]
        [SerializeField] private float ringRadius = 0.85f;
        [Tooltip("Bán kính lỗ trong của vòng gai, dùng để phóng to vừa mục tiêu lớn")]
        [SerializeField] private float ringInnerRadius = 0.55f;
        [SerializeField] private float growDuration = 0.25f;
        [SerializeField] private float wrapDuration = 0.18f;
        [SerializeField] private float wrapHeight = 0.45f;
        [SerializeField] private float witherDuration = 0.35f;

        private readonly List<Bramble> _brambles = new List<Bramble>();
        private readonly HashSet<ITargetable> _struck = new HashSet<ITargetable>();
        private readonly List<ITargetable> _touched = new List<ITargetable>();

        private BrambleWaveEffect _effect;
        private AbilityContext _context;
        private LayerMask _enemyMask;
        private Transform _casterTransform;
        private Vector3 _direction;
        private Quaternion _heading;
        private float _elapsed;
        private bool _hasHit;

        public void Launch(BrambleWaveEffect effect, in AbilityContext context)
        {
            _effect = effect;
            _context = context;
            _enemyMask = TargetQuery.GetEnemyMask(context.Caster);
            _casterTransform = context.Caster.transform;
            _direction = context.Direction;
            _heading = Quaternion.LookRotation(_direction);

            Vector3 center = _casterTransform.position + _direction * effect.StartOffset;
            transform.SetPositionAndRotation(center, _heading);

            Vector3 right = _heading * Vector3.right;
            float middle = (brambleBones.Length - 1) * 0.5f;

            for (int i = 0; i < brambleBones.Length; i++)
            {
                Transform bone = brambleBones[i];
                Vector3 start = center + right * ((i - middle) * effect.Spacing);
                start.y = FindGroundHeight(start, start.y);

                var bramble = new Bramble
                {
                    Bone = bone,
                    BaseScale = bone.localScale,
                    BaseRotation = Quaternion.Inverse(_heading) * bone.rotation,
                    GroundPoint = start,
                    // Lệch pha để năm vòng không lăn giống hệt nhau.
                    RollAngle = i * 73f
                };
                _brambles.Add(bramble);
                PoseRolling(bramble);
            }
        }

        private void Update()
        {
            if (_effect == null) return;

            float deltaTime = Time.deltaTime;
            _elapsed += deltaTime;
            float step = Mathf.Max(0f, _effect.SpeedOverTime.Evaluate(_elapsed)) * deltaTime;

            bool isAnyAlive = false;
            foreach (Bramble bramble in _brambles)
            {
                bramble.StateTime += deltaTime;
                switch (bramble.State)
                {
                    case BrambleState.Rolling: UpdateRolling(bramble, step, deltaTime); break;
                    case BrambleState.Wrapping: UpdateWrapping(bramble); break;
                    case BrambleState.Withering: UpdateWithering(bramble); break;
                }
                isAnyAlive |= bramble.State != BrambleState.Gone;
            }

            if (!isAnyAlive) Destroy(gameObject);
        }

        private void UpdateRolling(Bramble bramble, float step, float deltaTime)
        {
            step = Mathf.Min(step, _effect.Range - bramble.Travelled);
            bramble.Travelled += step;
            bramble.RollAngle += step / Mathf.Max(0.01f, ringRadius) * Mathf.Rad2Deg;

            Vector3 next = bramble.GroundPoint + _direction * step;
            float groundHeight = FindGroundHeight(next, next.y);
            next.y = Mathf.MoveTowards(next.y, groundHeight, GroundFollowSpeed * deltaTime);
            bramble.GroundPoint = next;
            PoseRolling(bramble);

            if (TryHit(bramble)) return;
            if (bramble.Travelled >= _effect.Range) Wither(bramble);
        }

        /// <summary>Vòng gai dừng khi chạm bất kỳ kẻ địch nào, kể cả kẻ đã bị vòng bên cạnh trói.</summary>
        private bool TryHit(Bramble bramble)
        {
            Vector3 center = bramble.GroundPoint + Vector3.up * _effect.HitRadius;
            TargetQuery.Collect(center, _effect.HitRadius, _enemyMask, _casterTransform, _touched);
            if (_touched.Count == 0) return false;

            float rootDuration = AbilityScaling.ByDistance(
                _effect.MinRootDuration, _effect.MaxRootDuration, bramble.Travelled, _effect.Range);

            ITargetable wrapped = null;
            float nearest = float.MaxValue;
            foreach (ITargetable target in _touched)
            {
                if (!_struck.Add(target)) continue;

                float distance = (target.Transform.position - bramble.GroundPoint).sqrMagnitude;
                Strike(target, rootDuration);
                if (distance >= nearest || !IsRooted(target)) continue;

                nearest = distance;
                wrapped = target;
            }

            if (wrapped != null) Wrap(bramble, wrapped);
            else Wither(bramble);
            return true;
        }

        private void Strike(ITargetable target, float rootDuration)
        {
            GameObject victim = target.Transform.gameObject;
            if (_effect.RootStatus != null)
            {
                ServiceLocator.Get<CombatResolver>()?.ApplyStatus(_context.Caster, victim, _effect.RootStatus, rootDuration);
            }

            Run(_effect.HitEffects, _context.WithHit(victim, target.Transform.position));

            if (_hasHit || _context.Caster == null) return;

            _hasHit = true;
            Run(_effect.FirstHitCasterEffects, _context.WithHit(_context.Caster, _context.Caster.transform.position));
        }

        private bool IsRooted(ITargetable target)
        {
            return IsAlive(target) && _effect.RootStatus != null && target.Status.Set.Has(_effect.RootStatus);
        }

        private static bool IsAlive(ITargetable target)
        {
            return target is Object unityObject && unityObject != null && !target.IsDead;
        }

        private void Wrap(Bramble bramble, ITargetable target)
        {
            bramble.State = BrambleState.Wrapping;
            bramble.StateTime = 0f;
            bramble.Target = target;
            bramble.WrapFrom = bramble.Bone.position;
            bramble.WrapFromRotation = bramble.Bone.rotation;

            var body = target.Transform.GetComponentInChildren<Collider>();
            float bodyRadius = body != null ? Mathf.Max(body.bounds.extents.x, body.bounds.extents.z) : 0f;
            bramble.WrapScale = Mathf.Max(1f, bodyRadius * 1.3f / Mathf.Max(0.01f, ringInnerRadius));
        }

        /// <summary>Vòng gai ngả nằm ngang quanh mục tiêu và giữ tới khi hết bị trói.</summary>
        private void UpdateWrapping(Bramble bramble)
        {
            if (!IsRooted(bramble.Target))
            {
                Wither(bramble);
                return;
            }

            float t = Mathf.SmoothStep(0f, 1f, bramble.StateTime / Mathf.Max(0.01f, wrapDuration));
            Quaternion flat = _heading * Quaternion.Euler(0f, 0f, 90f)
                                       * Quaternion.Euler(bramble.RollAngle, 0f, 0f) * bramble.BaseRotation;

            bramble.Bone.SetPositionAndRotation(
                Vector3.Lerp(bramble.WrapFrom, bramble.Target.Transform.position + Vector3.up * wrapHeight, t),
                Quaternion.Slerp(bramble.WrapFromRotation, flat, t));
            SetScale(bramble, Mathf.Lerp(1f, bramble.WrapScale, t));
        }

        private static void Wither(Bramble bramble)
        {
            bramble.State = BrambleState.Withering;
            bramble.StateTime = 0f;
            bramble.ScaleAtWither = bramble.CurrentScale;
        }

        private void UpdateWithering(Bramble bramble)
        {
            float t = Mathf.Clamp01(bramble.StateTime / Mathf.Max(0.01f, witherDuration));
            SetScale(bramble, bramble.ScaleAtWither * (1f - t));
            bramble.Bone.position += Vector3.down * (ringRadius / Mathf.Max(0.01f, witherDuration) * Time.deltaTime);
            if (t >= 1f) bramble.State = BrambleState.Gone;
        }

        private void PoseRolling(Bramble bramble)
        {
            float grow = Mathf.SmoothStep(0f, 1f, _elapsed / Mathf.Max(0.01f, growDuration));
            bramble.Bone.SetPositionAndRotation(
                bramble.GroundPoint + Vector3.up * (ringRadius * grow),
                _heading * Quaternion.Euler(bramble.RollAngle, 0f, 0f) * bramble.BaseRotation);
            SetScale(bramble, grow);
        }

        private static void SetScale(Bramble bramble, float scale)
        {
            bramble.CurrentScale = scale;
            bramble.Bone.localScale = bramble.BaseScale * scale;
        }

        /// <summary>Độ cao mặt đất dưới điểm cho trước, bỏ qua nhân vật để gai không leo lên đầu kẻ địch.</summary>
        private static float FindGroundHeight(Vector3 point, float fallback)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * GroundProbeUp, Vector3.down, GroundBuffer,
                GroundProbeUp + GroundProbeDepth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float nearest = float.MaxValue;
            float height = fallback;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = GroundBuffer[i];
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<ITargetable>() != null) continue;

                nearest = hit.distance;
                height = hit.point.y;
            }
            return height;
        }

        private static void Run(List<IAbilityEffect> effects, in AbilityContext context)
        {
            if (effects == null) return;
            foreach (IAbilityEffect effect in effects) effect?.Execute(context);
        }
    }
}
