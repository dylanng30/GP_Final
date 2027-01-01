using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>Lớp nước bao quanh người được bảo vệ: phồng lên khi tạo, tan ra khi khiên vỡ hoặc hết giờ.</summary>
    public sealed class WaterShieldVisual : MonoBehaviour, IReleasableVfx
    {
        private static readonly int RevealId = Shader.PropertyToID("_Reveal");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        [SerializeField] private Renderer shell;
        [Tooltip("Dải nước xoáy bên ngoài, dùng shader FlowRibbon")]
        [SerializeField] private Renderer swirl;
        [SerializeField] private float formDuration = 0.35f;
        [SerializeField] private float dissolveDuration = 0.45f;
        [SerializeField] private GameObject splashVfx;
        [SerializeField] private float splashScale = 1f;

        private MaterialPropertyBlock _block;
        private Vector3 _shellScale;
        private float _age;
        private bool _isReleased;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _shellScale = shell.transform.localScale;
            Apply(0f, 1f);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (!_isReleased)
            {
                float t = Mathf.Clamp01(_age / formDuration);
                float p = t - 1f;
                Apply(1f + p * p * (2.4f * p + 1.4f), 1f - t);
                return;
            }

            float fade = Mathf.Clamp01(_age / dissolveDuration);
            Apply(1f + fade * 0.25f, fade);
        }

        public void Release()
        {
            if (_isReleased) return;

            _isReleased = true;
            _age = 0f;
            transform.SetParent(null, true);
            foreach (ParticleSystem particles in GetComponentsInChildren<ParticleSystem>())
            {
                particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            if (splashVfx != null)
            {
                GameObject splash = VfxSpawner.Spawn(splashVfx, shell.transform.position, splashVfx.transform.rotation);
                splash.transform.localScale *= splashScale;
                VfxSpawner.MuteBuiltInAudio(splash);
                Destroy(splash, 2f);
            }
            Destroy(gameObject, dissolveDuration + 0.4f);
        }

        private void Apply(float scale, float dissolve)
        {
            shell.transform.localScale = _shellScale * scale;
            _block.SetFloat(DissolveId, dissolve);
            shell.SetPropertyBlock(_block);

            if (swirl == null) return;

            _block.SetFloat(RevealId, _isReleased ? 1f : 1f - dissolve);
            _block.SetFloat(FadeId, _isReleased ? 1f - dissolve : 1f);
            swirl.SetPropertyBlock(_block);
        }
    }
}
