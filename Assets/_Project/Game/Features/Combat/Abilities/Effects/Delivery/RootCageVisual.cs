using System.Collections.Generic;
using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>Rễ cây mọc từ đất quấn quanh người bị trói. Hết trói thì rễ rút xuống đất.</summary>
    public sealed class RootCageVisual : MonoBehaviour, IReleasableVfx
    {
        [SerializeField] private List<Transform> roots = new List<Transform>();
        [Tooltip("Bán kính thân mà prefab vừa khít. Mục tiêu to hơn thì cả lồng rễ phóng theo")]
        [SerializeField] private float fitRadius = 0.5f;
        [SerializeField] private float maxFitScale = 3f;
        [SerializeField] private float growDuration = 0.28f;
        [SerializeField] private float retractDuration = 0.4f;
        [Tooltip("Độ sâu rễ chìm xuống khi rút")]
        [SerializeField] private float depth = 1.6f;

        private float _age;
        private float _fit = 1f;
        private bool _isReleased;

        private void Start()
        {
            var target = GetComponentInParent<ITargetable>();
            var body = target != null ? target.Transform.GetComponentInChildren<Collider>() : null;
            if (body != null)
            {
                float radius = Mathf.Max(body.bounds.extents.x, body.bounds.extents.z);
                _fit = Mathf.Clamp(radius / fitRadius, 0.9f, maxFitScale);
            }

            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(_fit / parentScale.x, _fit / parentScale.y, _fit / parentScale.z);
            Pose(0f);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (!_isReleased)
            {
                Pose(_age / growDuration);
                return;
            }

            float t = Mathf.Clamp01(_age / retractDuration);
            transform.position += Vector3.down * (depth * _fit / retractDuration * Time.deltaTime * (0.4f + 1.2f * t));
            if (t >= 1f) Destroy(gameObject);
        }

        public void Release()
        {
            if (_isReleased) return;

            _isReleased = true;
            _age = 0f;
            transform.SetParent(null, true);
        }

        /// <summary>Từng rễ mọc lệch nhau một nhịp, trồi lên và siết vào thân.</summary>
        private void Pose(float progress)
        {
            for (int i = 0; i < roots.Count; i++)
            {
                float t = Mathf.Clamp01(progress * 1.6f - i * 0.6f / roots.Count);
                float eased = 1f - (1f - t) * (1f - t);
                float loose = Mathf.Lerp(1.5f, 1f, eased);
                roots[i].localScale = new Vector3(loose, Mathf.Max(0.001f, eased), loose);
            }
        }
    }
}
