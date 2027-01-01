using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Một vật thể trồi lên từ đất, đứng một lúc rồi kết thúc: cột đá rung nứt rồi vỡ, gai rễ rút xuống.
    /// Gốc mesh phải nằm ở mặt đất, thân hướng lên trục Y.
    /// </summary>
    public sealed class EruptingSpike : MonoBehaviour
    {
        private enum Ending
        {
            Retract,
            Shatter
        }

        [SerializeField] private Ending ending = Ending.Retract;
        [Tooltip("Chiều cao mesh, để biết phải chìm xuống bao sâu")]
        [SerializeField] private float height = 1f;
        [SerializeField] private float riseDuration = 0.16f;
        [Tooltip("Trồi quá đà rồi về đúng độ cao")]
        [SerializeField] private float overshoot = 1.7f;
        [SerializeField] private float holdDuration = 0.6f;
        [SerializeField] private float endDuration = 0.35f;
        [Tooltip("Biên độ rung khi nứt, chỉ dùng cho Shatter")]
        [SerializeField] private float crackShake = 0.04f;

        [Header("--- VFX ---")]
        [SerializeField] private GameObject eruptVfx;
        [SerializeField] private float eruptVfxScale = 0.6f;
        [SerializeField] private GameObject shatterVfx;
        [SerializeField] private float shatterVfxScale = 1f;

        private const float VfxLifetime = 3f;

        private Vector3 _ground;
        private float _depth;
        private float _age;
        private float _holdJitter;

        public void Erupt(float scale)
        {
            transform.localScale = Vector3.one * scale;
            _ground = transform.position;
            _depth = height * scale * 1.1f;
            // Lệch nhau một chút để cả vòng không biến mất cùng một khung hình.
            _holdJitter = Random.Range(0f, 0.15f);

            SetHeight(0f);
            SpawnVfx(eruptVfx, _ground, eruptVfxScale * scale);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float endStart = riseDuration + holdDuration + _holdJitter;

            if (_age < riseDuration)
            {
                SetHeight(EaseOutBack(_age / riseDuration));
                return;
            }

            if (_age < endStart)
            {
                SetHeight(1f);
                return;
            }

            float t = Mathf.Clamp01((_age - endStart) / Mathf.Max(0.01f, endDuration));
            if (ending == Ending.Shatter) Crack(t);
            else SetHeight(1f - t * t);

            if (t < 1f) return;

            if (ending == Ending.Shatter) SpawnVfx(shatterVfx, _ground + transform.up * (_depth * 0.35f), shatterVfxScale * transform.localScale.x);
            Destroy(gameObject);
        }

        private void Crack(float t)
        {
            SetHeight(1f);
            transform.position += Random.insideUnitSphere * (crackShake * t);
        }

        private void SetHeight(float ratio)
        {
            transform.position = _ground - transform.up * (_depth * (1f - ratio));
        }

        private float EaseOutBack(float t)
        {
            float p = t - 1f;
            return 1f + p * p * ((overshoot + 1f) * p + overshoot);
        }

        private static void SpawnVfx(GameObject prefab, Vector3 position, float scale)
        {
            if (prefab == null) return;

            GameObject vfx = VfxSpawner.Spawn(prefab, position, prefab.transform.rotation);
            vfx.transform.localScale *= scale;
            VfxSpawner.MuteBuiltInAudio(vfx);
            Destroy(vfx, VfxLifetime);
        }
    }
}
