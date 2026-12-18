using UnityEngine;

namespace Game.VFXs
{
    /// <summary>Chỉ dùng cho scene MermaidWaterSurf_Preview: cho nhân vật lướt vòng tròn, dừng, tăng tốc và chỉnh thông số sóng.</summary>
    public class MermaidWaterSurfPreview : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int GroundedId = Animator.StringToHash("IsGrounded");

        [SerializeField] private Transform _character;
        [SerializeField] private Animator _animator;
        [SerializeField] private MermaidWaterSurfVFX _vfx;
        [SerializeField] private Camera _camera;

        [Header("Camera")]
        [Tooltip("0 = nhìn từ sau, 90 = nhìn ngang như ảnh mẫu.")]
        [SerializeField] private float _yaw = 68f;
        [SerializeField, Range(-5f, 85f)] private float _pitch = 9f;
        [SerializeField, Range(2f, 14f)] private float _distance = 6.4f;

        [Header("Movement")]
        [SerializeField] private float _runSpeed = 5f;
        [SerializeField] private float _dashSpeed = 10f;
        [SerializeField] private float _radius = 14f;
        [SerializeField] private float _acceleration = 25f;

        private float _targetSpeed;
        private float _speed;
        private float _angle;

        /// <summary>0 = đứng yên.</summary>
        public float TargetSpeed { get => _targetSpeed; set => _targetSpeed = value; }
        public float Radius { get => _radius; set => _radius = Mathf.Max(1f, value); }

        public void SetReferences(Transform character, Animator animator, MermaidWaterSurfVFX vfx, Camera camera)
        {
            _character = character;
            _animator = animator;
            _vfx = vfx;
            _camera = camera;
        }

        public void SetView(float yaw, float pitch, float distance)
        {
            _yaw = yaw;
            _pitch = pitch;
            _distance = distance;
        }

        // Animation event của hero gọi tới HeroAnimatorController, vốn không có trong scene preview.
        private void Awake()
        {
            _animator.fireEvents = false;
            _animator.SetBool(GroundedId, true);
            _targetSpeed = _runSpeed;
        }

        private void Update()
        {
            _speed = Mathf.MoveTowards(_speed, _targetSpeed, _acceleration * Time.deltaTime);
            _animator.SetFloat(SpeedId, _speed / _runSpeed, 0.1f, Time.deltaTime);
            if (_speed <= 0f) return;

            _character.position += _character.forward * (_speed * Time.deltaTime);
            _character.Rotate(0f, _speed / _radius * Mathf.Rad2Deg * Time.deltaTime, 0f);
        }

        private void LateUpdate() => ApplyCamera();

        public void ApplyCamera()
        {
            Vector3 focus = _character.position + Vector3.up * 0.95f - _character.forward * 0.45f;
            Quaternion rotation = Quaternion.Euler(_pitch, _character.eulerAngles.y + _yaw, 0f);
            _camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * _distance, rotation);
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12f, 12f, 270f, 420f), GUI.skin.box);
            GUILayout.Label($"Presence {_vfx.Presence:0.00}   Intensity {_vfx.Intensity:0.00}   Speed {_speed:0.0}");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Stop")) _targetSpeed = 0f;
            if (GUILayout.Button("Surf")) _targetSpeed = _runSpeed;
            if (GUILayout.Button("Accelerate")) _targetSpeed = _dashSpeed;
            GUILayout.EndHorizontal();

            WaterSurfShape shape = _vfx.Shape;
            float width = Slider("Wave Width", shape.width, 0.2f, 4f);
            float height = Slider("Wave Height", shape.height, 0.3f, 4f);
            float curvature = Slider("Curvature", shape.curvature, 0f, 1.2f);
            if (width != shape.width || height != shape.height || curvature != shape.curvature)
            {
                shape.width = width;
                shape.height = height;
                shape.curvature = curvature;
                _vfx.Shape = shape;
            }
            _vfx.FlowSpeed = Slider("Flow Speed", _vfx.FlowSpeed, 0f, 8f);
            _vfx.GlowIntensity = Slider("Glow", _vfx.GlowIntensity, 0f, 4f);
            _vfx.EmissionRate = Slider("Emission Rate", _vfx.EmissionRate, 0f, 3f);
            _vfx.BubbleDensity = Slider("Bubble Density", _vfx.BubbleDensity, 0f, 3f);
            _vfx.FadeOutDuration = Slider("Fade Out", _vfx.FadeOutDuration, 0.05f, 4f);
            GUILayout.Space(6f);
            _yaw = Slider("Camera Yaw", _yaw, -180f, 180f);
            _pitch = Slider("Camera Pitch", _pitch, -5f, 85f);
            _distance = Slider("Camera Distance", _distance, 2f, 14f);
            GUILayout.EndArea();
        }

        private static float Slider(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}: {value:0.00}", GUILayout.Width(135f));
            value = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.EndHorizontal();
            return value;
        }
    }
}
