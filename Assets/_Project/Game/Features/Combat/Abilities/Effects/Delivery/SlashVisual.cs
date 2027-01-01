using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Lưỡi chém bằng mesh: quét hiện theo chiều vung, giữ rồi tan. Dùng cho từng nhát của chuỗi chém
    /// và cho luồng kiếm khí bay (holdDuration bằng thời gian bay).
    /// </summary>
    public sealed class SlashVisual : MonoBehaviour
    {
        private static readonly int RevealId = Shader.PropertyToID("_Reveal");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        [SerializeField] private Renderer[] blades;
        [SerializeField] private float revealDuration = 0.1f;
        [SerializeField] private float holdDuration = 0.05f;
        [SerializeField] private float fadeDuration = 0.2f;
        [Tooltip("Lưỡi chém nở thêm bấy nhiêu lần trong lúc tan")]
        [SerializeField] private float growth = 0.15f;

        private MaterialPropertyBlock _block;
        private Vector3 _baseScale;
        private float _age;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            _baseScale = transform.localScale;
            Apply();
        }

        private void Update()
        {
            _age += Time.deltaTime;
            Apply();
        }

        private void Apply()
        {
            float fade = Mathf.Clamp01((_age - revealDuration - holdDuration) / Mathf.Max(0.01f, fadeDuration));
            _block.SetFloat(RevealId, Mathf.Clamp01(_age / Mathf.Max(0.01f, revealDuration)));
            _block.SetFloat(FadeId, 1f - fade);
            foreach (Renderer blade in blades) blade.SetPropertyBlock(_block);
            transform.localScale = _baseScale * (1f + growth * fade);
        }
    }
}
