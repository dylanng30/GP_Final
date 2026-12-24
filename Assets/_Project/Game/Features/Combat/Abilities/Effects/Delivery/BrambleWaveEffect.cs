using System;
using System.Collections.Generic;
using Game.Combat.Domain;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Bức tường bụi gai theo kiểu chiêu cuối của Maokai (Nature's Grasp): các vòng gai lăn song song về phía trước,
    /// tăng tốc dần. Mỗi vòng dừng ở kẻ địch đầu tiên nó chạm và trói kẻ đó, đi càng xa trói càng lâu.
    /// </summary>
    [Serializable]
    public class BrambleWaveEffect : IAbilityEffect
    {
        public BrambleWave WavePrefab;

        [Header("--- Đường đi ---")]
        public float Range = 18f;
        [Tooltip("Khoảng cách từ người thi triển tới hàng gai lúc xuất phát")]
        public float StartOffset = 1f;
        [Tooltip("Tốc độ (m/s) theo số giây đã lăn")]
        public AnimationCurve SpeedOverTime = AnimationCurve.Linear(0f, 2f, 1.5f, 12f);
        [Tooltip("Khoảng cách giữa hai vòng gai cạnh nhau")]
        public float Spacing = 2f;
        [Tooltip("Bán kính va chạm của một vòng gai. Bằng nửa Spacing thì giữa các vòng không có khe hở")]
        public float HitRadius = 1f;

        [Header("--- Trói ---")]
        public StatusDefinitionSO RootStatus;
        public float MinRootDuration = 0.75f;
        public float MaxRootDuration = 2.25f;

        [Tooltip("Chạy trên từng mục tiêu bị trúng, mỗi mục tiêu một lần")]
        [SerializeReference] public List<IAbilityEffect> HitEffects = new List<IAbilityEffect>();

        [Tooltip("Chạy trên người thi triển, một lần, khi sóng trúng kẻ địch đầu tiên")]
        [SerializeReference] public List<IAbilityEffect> FirstHitCasterEffects = new List<IAbilityEffect>();

        public void Execute(in AbilityContext context)
        {
            if (context.Caster == null || WavePrefab == null) return;

            // Sóng tự chạy trên object riêng nên không bị dừng khi người chơi đổi hero giữa chừng.
            Object.Instantiate(WavePrefab).Launch(this, context);
        }
    }
}
