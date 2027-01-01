using System;
using System.Collections.Generic;
using Game.Gameplay.AI.Core;
using Game.Gameplay.AI.Gambit;
using Game.Gameplay.AI.GOAP;
using UnityEngine;

namespace Game.Gameplay.AI.Controllers
{
    /// <summary>
    /// MonoBehaviour Controller mở rộng dành cho Boss (Boss Bot Controller).
    /// Hỗ trợ Multi-Phase Engine: Tự động chuyển đổi bộ Gambit Rules và GOAP Goals khi máu xuống ngưỡng (Ví dụ Phase 2 dưới 50% HP).
    /// Hồi đầy máu (bỏ đuổi, hồi sinh) thì về lại pha 1. Hình ảnh và chỉ số của từng pha do BossRage lo.
    /// </summary>
    public class BossBotController : EnemyBotController
    {
        private const float FullHealthRatio = 0.99f;

        [Header("--- BOSS MULTI-PHASE CONFIG ---")]
        [Tooltip("Gambit Rules configuration used for Phase 2 of the Boss.")]
        [SerializeField] private List<GambitRuleSO> phase2GambitRules;
        [Tooltip("GOAP Goals configuration used for Phase 2 of the Boss.")]
        [SerializeField] private List<GOAPGoalSO> phase2GoapGoals;
        [Tooltip("Additional GOAP Actions available in Phase 2.")]
        [SerializeField] private List<GOAPActionBase> phase2AvailableActions;
        [Range(0f, 1f)]
        [SerializeField] private float phase2HealthThreshold = 0.5f;

        /// <summary>Đổi pha, tham số là true khi vào pha 2.</summary>
        public event Action<bool> PhaseChanged;

        public bool IsPhase2 { get; private set; }

        protected override void OnEnable()
        {
            base.OnEnable();
            SetPhase2(false);
        }

        protected override void Update()
        {
            base.Update();
            CheckAndTransitionPhase();
        }

        public void CheckAndTransitionPhase()
        {
            if (EntityInstance == null || EntityInstance.IsDead) return;

            if (!IsPhase2 && HealthPercentage <= phase2HealthThreshold)
            {
                SetPhase2(true);
                InitializeBrain(phase2GambitRules, phase2GoapGoals, phase2AvailableActions);
            }
            else if (IsPhase2 && HealthPercentage >= FullHealthRatio)
            {
                SetPhase2(false);
                InitializeDefaultBrain();
            }
        }

        private void SetPhase2(bool isPhase2)
        {
            var state = WorldState;
            state.SetState(AIWorldStateKey.IsBossPhase2, isPhase2);
            WorldState = state;

            if (IsPhase2 == isPhase2) return;

            IsPhase2 = isPhase2;
            PhaseChanged?.Invoke(isPhase2);
        }
    }
}
