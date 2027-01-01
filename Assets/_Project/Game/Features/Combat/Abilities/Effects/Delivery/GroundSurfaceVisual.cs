using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>Lớp phủ mặt đất của vùng kỹ năng (vũng nước mưa): hiện dần rồi mờ dần qua thuộc tính _Fade của shader.</summary>
    public sealed class GroundSurfaceVisual : MonoBehaviour
    {
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        [SerializeField] private Renderer surface;
        [SerializeField] private float startDelay;
        [SerializeField] private float fadeInDuration = 0.8f;
        [SerializeField] private float fadeOutDuration = 0.8f;

        private MaterialPropertyBlock _block;
        private float _delay;
        private float _fade;
        private bool _isLeaving;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _delay = startDelay;
            Apply();
        }

        public void FadeOut() => _isLeaving = true;

        private void Update()
        {
            _delay -= Time.deltaTime;
            if (_delay > 0f && !_isLeaving) return;

            float target = _isLeaving ? 0f : 1f;
            if (Mathf.Approximately(_fade, target)) return;

            _fade = Mathf.MoveTowards(_fade, target, Time.deltaTime / Mathf.Max(0.01f, _isLeaving ? fadeOutDuration : fadeInDuration));
            Apply();
        }

        private void Apply()
        {
            _block.SetFloat(FadeId, _fade);
            surface.SetPropertyBlock(_block);
        }
    }
}
