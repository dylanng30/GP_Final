using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// Tiếng lặp của một vật dài trên map như suối, sông dung nham. Chỉ dùng một AudioSource,
    /// luôn nằm ở điểm gần người nghe nhất trong danh sách điểm đã lấy mẫu dọc theo vật.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class AmbientEmitter : MonoBehaviour
    {
        private const float ScanInterval = 0.2f;
        private const float FollowSpeed = 6f;

        [SerializeField] private Vector3[] points = new Vector3[0];

        private AudioSource _source;
        private AudioListener _listener;
        private Vector3 _nearest;
        private float _scanTimer;

        public void SetPoints(Vector3[] worldPoints) => points = worldPoints;

        private void Awake() => _source = GetComponent<AudioSource>();

        private void Update()
        {
            if (points.Length == 0) return;

            _scanTimer -= Time.unscaledDeltaTime;
            if (_scanTimer <= 0f)
            {
                _scanTimer = ScanInterval;
                Scan();
            }
            if (_source.isPlaying)
            {
                transform.position = Vector3.Lerp(transform.position, _nearest, 1f - Mathf.Exp(-FollowSpeed * Time.unscaledDeltaTime));
            }
        }

        private void Scan()
        {
            if (_listener == null) _listener = FindAnyObjectByType<AudioListener>();
            if (_listener == null) return;

            Vector3 ear = _listener.transform.position;
            float best = float.MaxValue;
            foreach (Vector3 point in points)
            {
                float distance = (point - ear).sqrMagnitude;
                if (distance >= best) continue;

                best = distance;
                _nearest = point;
            }

            bool isAudible = best <= _source.maxDistance * _source.maxDistance;
            if (isAudible && !_source.isPlaying)
            {
                transform.position = _nearest;
                _source.Play();
            }
            else if (!isAudible && _source.isPlaying && (transform.position - _nearest).sqrMagnitude < 1f)
            {
                _source.Stop();
            }
        }
    }
}
