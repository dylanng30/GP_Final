using System.Collections;
using System.Collections.Generic;
using Dylanng;
using Game.Combat.Abilities.Events;
using UnityEngine;

namespace Game.Combat.Feedback
{
    /// <summary>Phát âm thanh cho PlayAudioEvent bằng một pool AudioSource 3D.</summary>
    public class CombatAudioPlayer : MonoBehaviour
    {
        private const int PoolSize = 24;
        private const float LoopFadeOut = 0.6f;

        private readonly List<AudioSource> _sources = new List<AudioSource>();
        private readonly Dictionary<string, float> _lastPlayTime = new Dictionary<string, float>();
        private CombatSoundBankSO _bank;
        private int _nextSource;

        private void Awake()
        {
            _bank = Resources.Load<CombatSoundBankSO>(CombatSoundBankSO.ResourcePath);
            if (_bank == null)
            {
                GameLogger.LogWarning($"[CombatAudioPlayer] Không tìm thấy Resources/{CombatSoundBankSO.ResourcePath}, sẽ không có âm thanh chiến đấu.");
                return;
            }

            var root = new GameObject("CombatAudioPool").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < PoolSize; i++)
            {
                var sourceObject = new GameObject("CombatAudio_" + i);
                sourceObject.transform.SetParent(root, false);
                _sources.Add(AddSource(sourceObject));
            }
        }

        private AudioSource AddSource(GameObject owner)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = _bank.SpatialBlend;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = _bank.MinDistance;
            source.maxDistance = _bank.MaxDistance;
            source.dopplerLevel = 0f;
            return source;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayAudioEvent>(OnPlayAudio);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayAudioEvent>(OnPlayAudio);
        }

        private void OnPlayAudio(PlayAudioEvent evt)
        {
            if (_bank == null || _sources.Count == 0) return;

            CombatSoundBankSO.Entry entry = _bank.Find(evt.AudioKey);
            if (entry == null || entry.Clips.Count == 0) return;

            float now = Time.unscaledTime;
            if (_lastPlayTime.TryGetValue(evt.AudioKey, out float last) && now - last < entry.MinInterval) return;
            _lastPlayTime[evt.AudioKey] = now;

            AudioClip clip = entry.Clips[Random.Range(0, entry.Clips.Count)];
            if (clip == null) return;

            if (evt.LoopDuration > 0f)
            {
                StartCoroutine(PlayLoop(entry, clip, evt.Position, evt.LoopDuration));
                return;
            }

            AudioSource source = TakeSource();
            source.transform.position = evt.Position;
            source.spatialBlend = entry.Is2D ? 0f : _bank.SpatialBlend;
            source.pitch = Random.Range(entry.PitchMin, entry.PitchMax);
            source.PlayOneShot(clip, entry.Volume * _bank.MasterVolume);
        }

        /// <summary>Ưu tiên nguồn đang rảnh, vì đổi pitch hay vị trí của nguồn đang phát sẽ làm méo âm dài như tiếng boss gầm.</summary>
        private AudioSource TakeSource()
        {
            for (int i = 0; i < _sources.Count; i++)
            {
                int index = (_nextSource + i) % _sources.Count;
                if (_sources[index].isPlaying) continue;

                _nextSource = (index + 1) % _sources.Count;
                return _sources[index];
            }

            AudioSource oldest = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % _sources.Count;
            return oldest;
        }

        private IEnumerator PlayLoop(CombatSoundBankSO.Entry entry, AudioClip clip, Vector3 position, float duration)
        {
            var loopObject = new GameObject("CombatAudioLoop_" + entry.Key);
            loopObject.transform.SetParent(transform, false);
            loopObject.transform.position = position;

            AudioSource source = AddSource(loopObject);
            float volume = entry.Volume * _bank.MasterVolume;
            source.spatialBlend = entry.Is2D ? 0f : _bank.SpatialBlend;
            source.clip = clip;
            source.loop = true;
            source.volume = volume;
            source.Play();

            yield return new WaitForSeconds(Mathf.Max(0f, duration - LoopFadeOut));

            for (float elapsed = 0f; elapsed < LoopFadeOut; elapsed += Time.deltaTime)
            {
                source.volume = volume * (1f - elapsed / LoopFadeOut);
                yield return null;
            }
            Destroy(loopObject);
        }
    }
}
