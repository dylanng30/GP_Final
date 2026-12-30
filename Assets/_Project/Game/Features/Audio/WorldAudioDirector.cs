using Dylanng;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// Chọn nhạc nền và tiếng môi trường theo AudioZone mà hero đang đứng, chuyển bài bằng crossfade.
    /// Ra khỏi mọi vùng thì giữ bài đang phát, nên đi giữa hai đảo không bị đổi nhạc qua lại.
    /// </summary>
    public sealed class WorldAudioDirector : MonoBehaviour
    {
        [SerializeField] private float musicFadeSeconds = 3f;
        [SerializeField] private float ambienceFadeSeconds = 2f;
        [SerializeField] private float scanInterval = 0.25f;

        private AudioZone[] _zones;
        private CrossfadeChannel _music;
        private CrossfadeChannel _ambience;
        private float _scanTimer;

        public AudioClip CurrentMusic => _music?.Clip;
        public AudioClip CurrentAmbience => _ambience?.Clip;

        private void Awake()
        {
            _zones = GetComponentsInChildren<AudioZone>();
            _music = new CrossfadeChannel(gameObject, musicFadeSeconds);
            _ambience = new CrossfadeChannel(gameObject, ambienceFadeSeconds);
        }

        private void Update()
        {
            _scanTimer -= Time.unscaledDeltaTime;
            if (_scanTimer <= 0f)
            {
                _scanTimer = scanInterval;
                HeroInstance hero = ServiceLocator.Get<PartyCombatManager>()?.GetActiveHero();
                if (hero != null)
                {
                    Select(AudioZoneLayer.Music, _music, hero.transform.position);
                    Select(AudioZoneLayer.Ambience, _ambience, hero.transform.position);
                }
            }

            // Thời gian thực để nhạc không khựng khi hitstop hay mở Shop.
            _music.Tick(Time.unscaledDeltaTime);
            _ambience.Tick(Time.unscaledDeltaTime);
        }

        private void Select(AudioZoneLayer layer, CrossfadeChannel channel, Vector3 position)
        {
            AudioZone best = null;
            float bestDistance = float.MaxValue;
            foreach (AudioZone zone in _zones)
            {
                if (zone == null || zone.Layer != layer || zone.Clip == null) continue;

                float distance = zone.DistanceTo(position);
                bool isBetter = distance < bestDistance || (distance == bestDistance && zone.Priority > best.Priority);
                if (!isBetter) continue;

                best = zone;
                bestDistance = distance;
            }

            // Ngoài mọi vùng: chỉ lấy vùng gần nhất khi chưa có gì đang phát.
            if (best == null || (bestDistance > 0f && channel.Clip != null)) return;
            channel.Play(best.Clip, best.Volume);
        }

        /// <summary>Hai AudioSource thay phiên nhau, bài mới to dần trong lúc bài cũ nhỏ dần.</summary>
        private sealed class CrossfadeChannel
        {
            private readonly float _fadeSeconds;
            private AudioSource _current;
            private AudioSource _previous;
            private float _volume;

            public AudioClip Clip => _current.clip;

            public CrossfadeChannel(GameObject owner, float fadeSeconds)
            {
                _fadeSeconds = Mathf.Max(0.01f, fadeSeconds);
                _current = CreateSource(owner);
                _previous = CreateSource(owner);
            }

            private static AudioSource CreateSource(GameObject owner)
            {
                var source = owner.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.volume = 0f;
                source.priority = 0;
                return source;
            }

            public void Play(AudioClip clip, float volume)
            {
                _volume = volume;
                if (_current.clip == clip) return;

                (_current, _previous) = (_previous, _current);
                // Quay lại vùng cũ khi bài đó chưa tắt hẳn thì phát tiếp, không chạy lại từ đầu.
                if (_current.clip == clip && _current.isPlaying) return;

                _current.clip = clip;
                _current.volume = 0f;
                _current.Play();
            }

            public void Tick(float deltaTime)
            {
                float step = deltaTime / _fadeSeconds;
                _current.volume = Mathf.MoveTowards(_current.volume, _volume, step * Mathf.Max(_volume, 0.01f));
                if (!_previous.isPlaying) return;

                _previous.volume = Mathf.MoveTowards(_previous.volume, 0f, step * Mathf.Max(_volume, 0.01f));
                if (_previous.volume <= 0f) _previous.Stop();
            }
        }
    }
}
