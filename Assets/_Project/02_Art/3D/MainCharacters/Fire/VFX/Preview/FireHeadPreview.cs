using UnityEngine;

namespace Game.VFXs
{
    /// <summary>Chỉ dùng cho scene FireHead_Preview: xoay camera 360°, đổi animation và chỉnh FireIntensity.</summary>
    public class FireHeadPreview : MonoBehaviour
    {
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int Attack = Animator.StringToHash("Attack");
        private static readonly int Skill = Animator.StringToHash("Skill_0");

        [SerializeField] private Transform _character;
        [SerializeField] private Animator _animator;
        [SerializeField] private FireHeadVFX _fire;
        [SerializeField] private Camera _camera;

        [Header("Camera")]
        [SerializeField] private float _yaw;
        [SerializeField, Range(-20f, 85f)] private float _pitch = 8f;
        [SerializeField, Range(1.2f, 8f)] private float _distance = 2.6f;
        [SerializeField] private float _turnSpeed = 30f;
        [SerializeField] private bool _autoRotate = true;

        [Header("Run")]
        [SerializeField] private float _runSpeed = 4f;
        [SerializeField] private float _runRadius = 3f;

        private bool _running;
        private float _runAngle;

        public bool Running { get => _running; set => _running = value; }
        public bool AutoRotate { get => _autoRotate; set => _autoRotate = value; }

        public void SetView(float yaw, float pitch, float distance)
        {
            _yaw = yaw;
            _pitch = pitch;
            _distance = distance;
        }

        public void Trigger(bool skill) => _animator.SetTrigger(skill ? Skill : Attack);

        // Animation event của hero gọi tới HeroAnimatorController, vốn không có trong scene preview.
        private void Awake() => _animator.fireEvents = false;

        private void Update()
        {
            if (_autoRotate) _yaw = Mathf.Repeat(_yaw + _turnSpeed * Time.deltaTime, 360f);

            _animator.SetFloat(Speed, _running ? 1f : 0f, 0.1f, Time.deltaTime);
            if (!_running) return;

            _runAngle += _runSpeed / _runRadius * Time.deltaTime;
            _character.SetPositionAndRotation(
                new Vector3(Mathf.Sin(_runAngle), 0f, Mathf.Cos(_runAngle)) * _runRadius,
                Quaternion.Euler(0f, _runAngle * Mathf.Rad2Deg + 90f, 0f));
        }

        private void LateUpdate()
        {
            Vector3 focus = _character.position + Vector3.up * 1.4f;
            Quaternion rotation = Quaternion.Euler(_pitch, _character.eulerAngles.y + 180f + _yaw, 0f);
            _camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * _distance, rotation);
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12f, 12f, 280f, 330f), GUI.skin.box);
            GUILayout.Label($"FireIntensity: {_fire.FireIntensity:0.00}");
            _fire.FireIntensity = GUILayout.HorizontalSlider(_fire.FireIntensity, 0f, FireHeadVFX.MaxIntensity);
            _fire.FireEnabled = GUILayout.Toggle(_fire.FireEnabled, " Fire Enabled");

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Idle")) _running = false;
            if (GUILayout.Button("Run")) _running = true;
            if (GUILayout.Button("Attack")) Trigger(false);
            if (GUILayout.Button("Skill")) Trigger(true);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            _autoRotate = GUILayout.Toggle(_autoRotate, " Auto Rotate 360°");
            GUILayout.Label($"Yaw {_yaw:0}°");
            _yaw = GUILayout.HorizontalSlider(_yaw, 0f, 360f);
            GUILayout.Label($"Pitch {_pitch:0}°");
            _pitch = GUILayout.HorizontalSlider(_pitch, -20f, 85f);
            GUILayout.Label($"Distance {_distance:0.0}");
            _distance = GUILayout.HorizontalSlider(_distance, 1.2f, 8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Front")) Snap(0f);
            if (GUILayout.Button("Left")) Snap(90f);
            if (GUILayout.Button("Back")) Snap(180f);
            if (GUILayout.Button("Right")) Snap(270f);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void Snap(float yaw)
        {
            _autoRotate = false;
            _yaw = yaw;
        }
    }
}
