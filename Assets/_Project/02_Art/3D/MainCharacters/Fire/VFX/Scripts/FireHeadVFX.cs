using System;
using UnityEngine;

namespace Game.VFXs
{
    /// <summary>
    /// Điều khiển toàn bộ lửa trên tóc: bật/tắt và cường độ. Đặt trên FireHead_VFX, con của Head Bone.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class FireHeadVFX : MonoBehaviour
    {
        [Serializable]
        public class Layer
        {
            public ParticleSystem system;
            [Tooltip("Số hạt/giây khi FireIntensity = 1.")]
            public float baseRate = 20f;
            [Tooltip("Mức ảnh hưởng của FireIntensity lên kích thước ngọn lửa.")]
            [Range(0f, 1f)] public float sizeResponse = 1f;
            [Tooltip("Mức bị gió tạt khi đầu di chuyển.")]
            [Range(0f, 2f)] public float dragResponse = 1f;
        }

        public const float MaxIntensity = 2f;

        [Header("Control")]
        [SerializeField] private bool _fireEnabled = true;
        [Tooltip("0 = tắt, 1 = chuẩn, 2 = bùng cháy.")]
        [SerializeField, Range(0f, MaxIntensity)] private float _fireIntensity = 1f;
        [Tooltip("Tốc độ chuyển tiếp cường độ lúc chạy game (đơn vị/giây).")]
        [SerializeField, Min(0.1f)] private float _blendSpeed = 3f;

        [Header("Movement Drag")]
        [Tooltip("Lửa tạt ngược hướng di chuyển. 0 = tắt.")]
        [SerializeField, Min(0f)] private float _dragStrength = 0.12f;
        [SerializeField, Min(0f)] private float _maxDrag = 0.45f;

        [SerializeField] private Layer[] _layers = Array.Empty<Layer>();

        [Tooltip("Vỏ lửa che mũ tóc (tùy chọn).")]
        [SerializeField] private Renderer _shell;
        [Tooltip("Các lọn tóc lửa dạng mesh (tùy chọn).")]
        [SerializeField] private Renderer _locks;
        [Tooltip("Độ lệch ở ngọn lọn lửa khi bị gió tạt tối đa (m).")]
        [SerializeField, Min(0f)] private float _lockBend = 0.16f;

        private static readonly int BurnId = Shader.PropertyToID("_Burn");

        private static readonly int GrowId = Shader.PropertyToID("_Grow");
        private static readonly int WindId = Shader.PropertyToID("_Wind");

        private MaterialPropertyBlock _shellBlock;
        private MaterialPropertyBlock _locksBlock;
        private float _current = -1f;
        private Vector3 _lastPosition;
        private Vector3 _drag;

        public float FireIntensity
        {
            get => _fireIntensity;
            set
            {
                _fireIntensity = Mathf.Clamp(value, 0f, MaxIntensity);
                if (!Application.isPlaying) ApplyIntensity(Target);
            }
        }

        public bool FireEnabled
        {
            get => _fireEnabled;
            set
            {
                _fireEnabled = value;
                if (!Application.isPlaying) ApplyIntensity(Target);
            }
        }

        private float Target => _fireEnabled ? _fireIntensity : 0f;

        public void SetLayers(Layer[] layers, Renderer shell = null, Renderer locks = null)
        {
            _layers = layers;
            _shell = shell;
            _locks = locks;
            ApplyIntensity(Target);
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _drag = Vector3.zero;
            ApplyIntensity(Target);
        }

        private void OnValidate()
        {
            if (!Application.isPlaying) ApplyIntensity(Target);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;

            if (!Mathf.Approximately(_current, Target))
            {
                ApplyIntensity(Mathf.MoveTowards(_current, Target, _blendSpeed * Time.deltaTime));
            }

            UpdateDrag();
        }

        private void ApplyIntensity(float value)
        {
            _current = value;
            // Lửa nhỏ thì thấp dần trước rồi mới thưa, để tóc không bị hở lỗ chỗ.
            float rate = value <= 1f ? Mathf.Sqrt(value) : Mathf.Lerp(1f, 1.35f, value - 1f);
            float height = value <= 1f ? Mathf.Lerp(0.35f, 1f, value) : Mathf.Lerp(1f, 1.6f, value - 1f);
            float width = value <= 1f ? Mathf.Lerp(0.75f, 1f, value) : Mathf.Lerp(1f, 1.2f, value - 1f);

            foreach (Layer layer in _layers)
            {
                if (layer == null || layer.system == null) continue;

                var emission = layer.system.emission;
                emission.rateOverTimeMultiplier = layer.baseRate * rate;

                var size = layer.system.sizeOverLifetime;
                size.xMultiplier = Mathf.Lerp(1f, width, layer.sizeResponse);
                size.yMultiplier = Mathf.Lerp(1f, height, layer.sizeResponse);
            }

            ApplyShell(value);
            ApplyLocks();
        }

        private void ApplyShell(float value)
        {
            if (_shell == null) return;

            // Vỏ tan dần ở nửa dưới của dải cường độ, trả lại tóc gốc khi tắt lửa.
            float burn = Mathf.Clamp01(value * 2f);
            _shell.enabled = burn > 0f;
            _shellBlock ??= new MaterialPropertyBlock();
            _shellBlock.SetFloat(BurnId, burn);
            _shell.SetPropertyBlock(burn < 1f ? _shellBlock : null);
        }

        private void ApplyLocks()
        {
            if (_locks == null) return;

            // Ngọn ngắn lại thành tóc lửa cụt khi yếu, vươn dài khi bùng cháy.
            float grow = _current <= 1f ? Mathf.Pow(Mathf.Max(0f, _current), 0.6f) : Mathf.Lerp(1f, 1.4f, _current - 1f);
            _locks.enabled = grow > 0.02f;

            Vector3 wind = _maxDrag > 0f ? transform.InverseTransformDirection(_drag / _maxDrag) * _lockBend : Vector3.zero;
            _locksBlock ??= new MaterialPropertyBlock();
            _locksBlock.SetFloat(GrowId, grow);
            _locksBlock.SetVector(WindId, wind);
            _locks.SetPropertyBlock(_locksBlock);
        }

        private void UpdateDrag()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 velocity = (transform.position - _lastPosition) / dt;
            _lastPosition = transform.position;

            // Dịch chuyển tức thời (teleport/spawn) không được tính là gió.
            if (velocity.sqrMagnitude > 900f) velocity = Vector3.zero;

            Vector3 target = Vector3.ClampMagnitude(new Vector3(-velocity.x, 0f, -velocity.z) * _dragStrength, _maxDrag);
            _drag = Vector3.Lerp(_drag, target, 1f - Mathf.Exp(-8f * dt));
            ApplyLocks();

            foreach (Layer layer in _layers)
            {
                if (layer == null || layer.system == null) continue;

                var force = layer.system.forceOverLifetime;
                force.x = _drag.x * layer.dragResponse;
                force.z = _drag.z * layer.dragResponse;
            }
        }
    }
}
