using System;
using UnityEngine;

namespace Game.VFXs
{
    /// <summary>
    /// Sóng nước nâng Mermaid khi di chuyển. Chỉ đọc chuyển động của transform, không đụng tới gameplay.
    /// Đặt làm con của transform gốc nhân vật (+Z là hướng mặt, gốc nằm dưới chân).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class MermaidWaterSurfVFX : MonoBehaviour
    {
        [Serializable]
        public class Layer
        {
            public ParticleSystem system;
            [Tooltip("Số hạt/giây khi Intensity = 1.")]
            public float baseRate = 20f;
            [Tooltip("Mức tăng số hạt khi tăng tốc. 0 = không đổi.")]
            [Range(0f, 2f)] public float rateResponse = 1f;
            [Tooltip("Mức tăng lực bắn khi tăng tốc. 0 = không đổi.")]
            [Range(0f, 2f)] public float speedResponse = 0.6f;
            [Tooltip("Bong bóng dùng Bubble Density thay vì Emission Rate.")]
            public bool isBubble;
            [Tooltip("Lấy điểm phun trên mép sóng sinh từ code.")]
            public bool emitFromCrest;
        }

        public const float MaxIntensity = 2f;

        private static readonly int PresenceId = Shader.PropertyToID("_Presence");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int PhaseId = Shader.PropertyToID("_Phase");
        private static readonly int BendId = Shader.PropertyToID("_Bend");
        private static readonly int GlowScaleId = Shader.PropertyToID("_GlowScale");

        [Header("Wave Shape")]
        [SerializeField] private WaterSurfShape _shape = WaterSurfShape.Default;

        [Header("Look")]
        [Tooltip("Tốc độ nước chảy về phía sau (m/s) khi Intensity = 1.")]
        [SerializeField, Range(0f, 8f)] private float _flowSpeed = 2.2f;
        [SerializeField, Range(0f, 4f)] private float _glowIntensity = 1f;

        [Header("Particles")]
        [Tooltip("Nhân với số giọt nước và bọt.")]
        [SerializeField, Range(0f, 3f)] private float _emissionRate = 1f;
        [Tooltip("Nhân với số bong bóng.")]
        [SerializeField, Range(0f, 3f)] private float _bubbleDensity = 1f;

        [Header("Movement Response")]
        [Tooltip("Tốc độ di chuyển (m/s) ứng với Intensity = 1.")]
        [SerializeField, Min(0.1f)] private float _referenceSpeed = 5f;
        [Tooltip("Chậm hơn mức này (m/s) coi như đứng yên, sóng sẽ tan.")]
        [SerializeField, Min(0f)] private float _minSpeed = 0.6f;
        [Tooltip("Sóng bùng lên khi tăng tốc. 0 = tắt.")]
        [SerializeField, Range(0f, 1f)] private float _accelerationBoost = 0.45f;
        [SerializeField, Min(0.01f)] private float _fadeInDuration = 0.35f;
        [SerializeField, Min(0.01f)] private float _fadeOutDuration = 0.9f;
        [Tooltip("Độ trễ khi sóng xoay theo nhân vật (giây).")]
        [SerializeField, Min(0f)] private float _turnLag = 0.12f;
        [Tooltip("Đuôi sóng uốn theo vệt đường đi tối đa khi bẻ lái (m).")]
        [SerializeField, Min(0f)] private float _maxTurnBend = 0.55f;

        [Header("Attachment")]
        [Tooltip("Xương đuôi (tùy chọn): sóng nhấp nhô nhẹ theo nhịp bơi.")]
        [SerializeField] private Transform _tailBone;
        [SerializeField, Range(0f, 1f)] private float _tailFollow = 0.5f;
        [Tooltip("Lớp mặt đất để đặt vòng gợn nước.")]
        [SerializeField] private LayerMask _groundMask = ~0;
        [Tooltip("Cao hơn mặt đất mức này (m) thì vòng gợn nước biến mất.")]
        [SerializeField, Min(0.1f)] private float _rippleMaxHeight = 1.2f;

        [Header("Preview")]
        [Tooltip("Hiện sóng trong Scene view khi không chạy game để chỉnh hình dáng.")]
        [SerializeField] private bool _previewInEditMode;
        [SerializeField, Range(0f, MaxIntensity)] private float _previewIntensity = 1f;

        [Header("References")]
        [SerializeField] private Transform _waveRoot;
        [SerializeField] private MeshFilter _wave;
        [SerializeField] private MeshFilter _ribbons;
        [SerializeField] private Renderer _ripple;
        [SerializeField] private Layer[] _layers = Array.Empty<Layer>();

        private Mesh _waveMesh;
        private Mesh _ribbonMesh;
        private Mesh _emitterMesh;
        private MeshRenderer _waveRenderer;
        private MeshRenderer _ribbonRenderer;
        private MaterialPropertyBlock _block;
        private float[] _startSpeeds = Array.Empty<float>();

        private bool _shapeDirty = true;
        private Vector3 _lastPosition;
        private float _speed;
        private float _smoothedSpeed;
        private float _boost;
        private float _presence;
        private float _intensity;
        private float _phase;
        private float _bend;
        private float _waveYaw;
        private float _yawVelocity;
        private float _tailRest;
        private float _tailOffset;
        private float _rippleFade;

        /// <summary>0 = đã tan hết, 1 = sóng dâng đầy đủ.</summary>
        public float Presence => _presence;
        public float Intensity => _intensity;

        public WaterSurfShape Shape
        {
            get => _shape;
            set { _shape = value; _shapeDirty = true; }
        }

        public float FlowSpeed { get => _flowSpeed; set => _flowSpeed = Mathf.Max(0f, value); }
        public float GlowIntensity { get => _glowIntensity; set => _glowIntensity = Mathf.Max(0f, value); }
        public float EmissionRate { get => _emissionRate; set => _emissionRate = Mathf.Max(0f, value); }
        public float BubbleDensity { get => _bubbleDensity; set => _bubbleDensity = Mathf.Max(0f, value); }
        public float FadeOutDuration { get => _fadeOutDuration; set => _fadeOutDuration = Mathf.Max(0.01f, value); }
        public Transform TailBone { get => _tailBone; set => _tailBone = value; }

        private float TailHeight => _tailBone != null ? transform.InverseTransformPoint(_tailBone.position).y : 0f;

        public void SetReferences(Transform waveRoot, MeshFilter wave, MeshFilter ribbons, Renderer ripple, Layer[] layers)
        {
            _waveRoot = waveRoot;
            _wave = wave;
            _ribbons = ribbons;
            _ripple = ripple;
            _layers = layers;
        }

        private void OnEnable()
        {
            if (_waveRoot == null || _wave == null || _ribbons == null || _ripple == null) return;

            _waveRenderer = _wave.GetComponent<MeshRenderer>();
            _ribbonRenderer = _ribbons.GetComponent<MeshRenderer>();
            _block ??= new MaterialPropertyBlock();
            ResetMotion();

            if (Application.isPlaying)
            {
                _shapeDirty = true;
                RebuildIfNeeded();
                _startSpeeds = new float[_layers.Length];
                for (int i = 0; i < _layers.Length; i++)
                {
                    if (_layers[i].system != null) _startSpeeds[i] = _layers[i].system.main.startSpeedMultiplier;
                }
                UpdateParticles();
            }
            Refresh();
        }

        private void OnDisable()
        {
            // Trả lại tốc độ gốc để lần bật sau không nhân chồng.
            for (int i = 0; i < _startSpeeds.Length; i++)
            {
                if (_layers[i].system == null) continue;
                var main = _layers[i].system.main;
                main.startSpeedMultiplier = _startSpeeds[i];
            }
            _startSpeeds = Array.Empty<float>();
        }

        private void OnDestroy()
        {
            DestroyMesh(_waveMesh);
            DestroyMesh(_ribbonMesh);
            DestroyMesh(_emitterMesh);
        }

        private void OnValidate() => _shapeDirty = true;

        private void LateUpdate()
        {
            if (_waveRenderer == null) return;

            if (Application.isPlaying)
            {
                float dt = Time.deltaTime;
                if (dt <= 0f) return;
                UpdateMotion(dt);
                UpdateTransform(dt);
                UpdateParticles();
            }
            Refresh();
        }

        private void ResetMotion()
        {
            _lastPosition = transform.position;
            _speed = _smoothedSpeed = _boost = _presence = _intensity = _phase = _bend = 0f;
            _yawVelocity = _tailOffset = 0f;
            _rippleFade = 1f;
            _waveYaw = transform.eulerAngles.y;
            _tailRest = TailHeight;
        }

        private void UpdateMotion(float dt)
        {
            Vector3 velocity = (transform.position - _lastPosition) / dt;
            _lastPosition = transform.position;
            velocity.y = 0f;
            // Dịch chuyển tức thời (teleport/spawn) không phải là lướt sóng.
            if (velocity.sqrMagnitude > 900f) velocity = Vector3.zero;

            float raw = velocity.magnitude;
            // Bị đẩy lùi thì không lướt sóng.
            if (raw > 0.01f) raw *= Mathf.InverseLerp(-0.5f, 0.3f, Vector3.Dot(velocity / raw, transform.forward));

            _speed = Mathf.Lerp(_speed, raw, 1f - Mathf.Exp(-14f * dt));
            float previous = _smoothedSpeed;
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, _speed, 1f - Mathf.Exp(-4f * dt));
            float acceleration = Mathf.Max(0f, (_smoothedSpeed - previous) / dt) / _referenceSpeed;
            float boostTarget = Mathf.Clamp01(acceleration * 0.5f) * _accelerationBoost;
            _boost = boostTarget > _boost
                ? Mathf.Lerp(_boost, boostTarget, 1f - Mathf.Exp(-12f * dt))
                : Mathf.MoveTowards(_boost, boostTarget, dt * 0.6f);

            bool moving = _speed > _minSpeed;
            _presence = Mathf.MoveTowards(_presence, moving ? 1f : 0f, dt / (moving ? _fadeInDuration : _fadeOutDuration));

            // Khi dừng giữ nguyên cường độ cuối để sóng tan theo Presence thay vì tụt đột ngột.
            if (moving)
            {
                float target = Mathf.Min(0.35f + 0.65f * _speed / _referenceSpeed + _boost, MaxIntensity);
                _intensity = Mathf.Lerp(_intensity, target, 1f - Mathf.Exp(-7f * dt));
            }

            if (_presence <= 0f) _phase = 0f;
            else _phase += _flowSpeed * Mathf.Lerp(0.5f, 1.5f, _intensity * 0.5f) * dt;
        }

        private void UpdateTransform(float dt)
        {
            float targetYaw = transform.eulerAngles.y;
            if (_presence <= 0f)
            {
                _waveYaw = targetYaw;
                _yawVelocity = 0f;
            }
            _waveYaw = Mathf.SmoothDampAngle(_waveYaw, targetYaw, ref _yawVelocity, _turnLag, Mathf.Infinity, dt);
            float lag = Mathf.Clamp(Mathf.DeltaAngle(targetYaw, _waveYaw), -40f, 40f);
            _waveYaw = targetYaw + lag;

            // Đuôi sóng uốn theo vệt đường vừa đi: rẽ phải thì vệt cũ nằm bên phải nhân vật.
            float bend = Mathf.Clamp(_yawVelocity / 220f, -1f, 1f) * _maxTurnBend;
            _bend = Mathf.Lerp(_bend, bend, 1f - Mathf.Exp(-6f * dt));

            float tail = TailHeight;
            _tailRest = Mathf.Lerp(_tailRest, tail, 1f - Mathf.Exp(-1.2f * dt));
            float offset = Mathf.Clamp(tail - _tailRest, -0.15f, 0.15f) * _tailFollow;
            _tailOffset = Mathf.Lerp(_tailOffset, offset, 1f - Mathf.Exp(-10f * dt));

            _waveRoot.localPosition = new Vector3(0f, Mathf.Max(0f, _tailOffset + 0.02f), 0f);
            _waveRoot.localRotation = Quaternion.Euler(0f, lag, 0f);

            if (_presence > 0f) UpdateRipple(dt);
        }

        private void UpdateRipple(float dt)
        {
            // Nhảy lên cao thì vòng nước ở lại mặt đất và mờ đi, không bay theo nhân vật.
            Vector3 origin = transform.position + Vector3.up * 0.5f;
            bool hit = Physics.Raycast(origin, Vector3.down, out RaycastHit ground, 0.5f + _rippleMaxHeight, _groundMask, QueryTriggerInteraction.Ignore);
            float target = hit ? 1f - Mathf.Clamp01((ground.distance - 0.5f) / _rippleMaxHeight) : 0f;
            _rippleFade = Mathf.MoveTowards(_rippleFade, target, dt * 5f);
            if (!hit) return;

            Transform ripple = _ripple.transform;
            Vector3 position = ripple.position;
            position.y = ground.point.y + 0.03f;
            ripple.position = position;
        }

        private void UpdateParticles()
        {
            // Khi tan thì ngừng phun sớm hơn sóng, để hạt còn lại rơi nốt.
            float gate = Mathf.Clamp01(_presence * 2f - 0.8f);
            for (int i = 0; i < _startSpeeds.Length; i++)
            {
                Layer layer = _layers[i];
                if (layer.system == null) continue;

                float density = layer.isBubble ? _bubbleDensity : _emissionRate;
                var emission = layer.system.emission;
                emission.rateOverTimeMultiplier = layer.baseRate * density * gate * Mathf.Max(0.2f, 1f + (_intensity - 1f) * layer.rateResponse);

                var main = layer.system.main;
                main.startSpeedMultiplier = _startSpeeds[i] * Mathf.Max(0.3f, 1f + (_intensity - 1f) * layer.speedResponse);
            }
        }

        private void Refresh()
        {
            bool playing = Application.isPlaying;
            float presence = playing ? _presence : _previewInEditMode ? 1f : 0f;
            float intensity = playing ? _intensity : _previewIntensity;
            bool visible = presence > 0.001f;

            // forceRenderingOff không được serialize nên không làm bẩn prefab instance.
            _waveRenderer.forceRenderingOff = !visible;
            _ribbonRenderer.forceRenderingOff = !visible;
            _ripple.forceRenderingOff = !visible || _rippleFade <= 0f;
            if (!visible) return;

            RebuildIfNeeded();
            _block.Clear();
            _block.SetFloat(PresenceId, presence);
            _block.SetFloat(IntensityId, intensity);
            _block.SetFloat(PhaseId, _phase);
            _block.SetFloat(BendId, _bend);
            _block.SetFloat(GlowScaleId, _glowIntensity * Mathf.Lerp(0.75f, 1.25f, intensity * 0.5f));
            _waveRenderer.SetPropertyBlock(_block);
            _ribbonRenderer.SetPropertyBlock(_block);

            _block.SetFloat(PresenceId, presence * _rippleFade);
            _ripple.SetPropertyBlock(_block);
        }

        private void RebuildIfNeeded()
        {
            if (!_shapeDirty && _waveMesh != null) return;
            _shapeDirty = false;

            WaterSurfMeshBuilder.BuildWave(EnsureMesh(ref _waveMesh, "MermaidWave"), _shape);
            WaterSurfMeshBuilder.BuildRibbons(EnsureMesh(ref _ribbonMesh, "MermaidWaveRibbons"), _shape);
            _wave.sharedMesh = _waveMesh;
            _ribbons.sharedMesh = _ribbonMesh;
            if (!Application.isPlaying) return;

            WaterSurfMeshBuilder.BuildEmitter(EnsureMesh(ref _emitterMesh, "MermaidWaveEmitter"), _shape);
            foreach (Layer layer in _layers)
            {
                if (!layer.emitFromCrest || layer.system == null) continue;
                var emitter = layer.system.shape;
                emitter.shapeType = ParticleSystemShapeType.Mesh;
                emitter.mesh = _emitterMesh;
            }
        }

        private static Mesh EnsureMesh(ref Mesh mesh, string name)
        {
            if (mesh == null) mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            return mesh;
        }

        private static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }
}
