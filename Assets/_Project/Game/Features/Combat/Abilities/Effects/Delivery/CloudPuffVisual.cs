using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>Cụm mây bằng mesh: phồng lên lệch nhịp nhau, lững lờ, rồi thu lại khi vùng mưa tan. Cụm nào sát camera thì thu nhỏ để không che hero và quái.</summary>
    public sealed class CloudPuffVisual : MonoBehaviour
    {
        [SerializeField] private List<Transform> puffs = new List<Transform>();
        [SerializeField] private float growDuration = 0.55f;
        [SerializeField] private float shrinkDuration = 0.7f;
        [SerializeField] private float driftHeight = 0.12f;
        [Tooltip("Cụm mây gần camera hơn khoảng này thì ẩn hẳn, tính bằng mét.")]
        [SerializeField] private float hiddenCameraDistance = 4.5f;
        [Tooltip("Cụm mây xa camera hơn khoảng này thì hiện đủ cỡ, tính bằng mét.")]
        [SerializeField] private float fullCameraDistance = 6.5f;

        private readonly List<Vector3> _scales = new List<Vector3>();
        private readonly List<Vector3> _positions = new List<Vector3>();
        private float _age;
        private float _leaveAge = -1f;
        private Transform _camera;

        private void Awake()
        {
            foreach (Transform puff in puffs)
            {
                _scales.Add(puff.localScale);
                _positions.Add(puff.localPosition);
            }
            if (Camera.main != null) _camera = Camera.main.transform;
            Pose();
        }

        public void FadeOut() => _leaveAge = _age;

        private void Update()
        {
            _age += Time.deltaTime;
            Pose();
        }

        private void Pose()
        {
            for (int i = 0; i < puffs.Count; i++)
            {
                float t = Mathf.Clamp01((_age - i * 0.06f) / growDuration);
                float p = t - 1f;
                float size = Mathf.Max(0f, 1f + p * p * (2.2f * p + 1.2f));
                if (_leaveAge >= 0f) size *= 1f - Mathf.SmoothStep(0f, 1f, (_age - _leaveAge) / shrinkDuration);

                puffs[i].localPosition = _positions[i] + Vector3.up * (Mathf.Sin(_age * 1.6f + i * 1.9f) * driftHeight);
                puffs[i].localScale = _scales[i] * Mathf.Max(0.001f, size * CameraClearance(puffs[i].position));
            }
        }

        /// <summary>0 khi cụm mây sát camera, 1 khi đủ xa.</summary>
        private float CameraClearance(Vector3 position)
        {
            if (_camera == null) return 1f;

            float distance = Vector3.Distance(_camera.position, position);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hiddenCameraDistance, fullCameraDistance, distance));
        }
    }
}
