using Dylanng;
using Game.Combat.Abilities.Events;
using Game.Gameplay.Entities;
using UnityEngine;
using UnityEngine.VFX;

namespace Game.Combat.Feedback
{
    /// <summary>
    /// Gắn trên VFX khiên bao quanh một actor: mỗi lần actor đó trúng đòn, sinh gợn sóng trên mặt khiên
    /// ở phía đòn đánh tới. Gợn sóng là VFX Graph có thuộc tính Vector3 "SphereCenter" (bộ Gabriel Aguiar).
    /// </summary>
    public sealed class ShieldHitRipple : MonoBehaviour
    {
        private static readonly int SphereCenterId = Shader.PropertyToID("SphereCenter");

        [SerializeField] private GameObject ripplePrefab;
        [Tooltip("Mặt khiên, gợn sóng được gắn làm con của object này. Để trống dùng chính object này")]
        [SerializeField] private Transform shieldSurface;
        [Tooltip("Bán kính khiên theo world, dùng để đặt điểm va chạm lên mặt khiên")]
        [SerializeField] private float shieldRadius = 1.4f;
        [SerializeField] private float rippleLifetime = 2f;
        [Tooltip("Khoảng cách tối thiểu giữa hai gợn sóng, tránh quá nhiều khi trúng sát thương theo nhịp")]
        [SerializeField] private float minInterval = 0.12f;

        private GameObject _owner;
        private float _nextRippleTime;

        private void OnEnable()
        {
            var targetable = GetComponentInParent<ITargetable>();
            _owner = targetable != null ? targetable.Transform.gameObject : null;
            if (shieldSurface == null) shieldSurface = transform;
            EventBus.Subscribe<DamageDealtEvent>(OnDamageDealt);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DamageDealtEvent>(OnDamageDealt);
        }

        private void OnDamageDealt(DamageDealtEvent evt)
        {
            if (ripplePrefab == null || _owner == null || evt.Target != _owner || evt.IsPeriodic) return;
            if (Time.time < _nextRippleTime) return;
            _nextRippleTime = Time.time + minInterval;

            Vector3 center = shieldSurface.position;
            Vector3 from = evt.Caster != null ? evt.Caster.transform.position + Vector3.up : evt.HitPoint;
            Vector3 direction = from - center;
            if (direction.sqrMagnitude < 0.0001f) direction = _owner.transform.forward;
            Vector3 contact = center + direction.normalized * shieldRadius;

            GameObject ripple = Instantiate(ripplePrefab, shieldSurface);
            var vfx = ripple.GetComponent<VisualEffect>();
            if (vfx != null && vfx.HasVector3(SphereCenterId)) vfx.SetVector3(SphereCenterId, contact);
            Destroy(ripple, rippleLifetime);
        }
    }
}
