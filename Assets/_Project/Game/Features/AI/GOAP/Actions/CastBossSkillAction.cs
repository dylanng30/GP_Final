using Game.Combat;
using Game.Gameplay.AI.Core;
using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Gameplay.AI.GOAP.Actions
{
    /// <summary>
    /// Quái tung một skill trong danh sách abilities của HeroInstance khi mục tiêu ở đúng tầm.
    /// Cooldown, thời gian tụ lực và thu thế đều lấy từ AbilitySO. Action không giữ trạng thái riêng
    /// nên nhiều con quái dùng chung một asset được.
    /// </summary>
    [CreateAssetMenu(fileName = "Action_CastBossSkill", menuName = "Dylanng/AI/GOAP/Actions/Cast Boss Skill")]
    public class CastBossSkillAction : GOAPActionBase
    {
        [Header("--- SKILL ---")]
        [Tooltip("Slot trong danh sách abilities: 0 = Skill1")]
        [SerializeField] private int skillIndex = AbilitySlot.Skill1;
        [Tooltip("Khoảng cách tâm tới tâm để tung skill")]
        [SerializeField] private float minRange = 0f;
        [SerializeField] private float maxRange = 4f;

        protected override void EnsureInitialized()
        {
            base.EnsureInitialized();
            if (_preconditionsMask.StateMask == 0)
            {
                _preconditionsMask.SetState(AIWorldStateKey.TargetExists, true);
                _preconditionsValues.SetState(AIWorldStateKey.TargetExists, true);
            }
            if (_effectsMask.StateMask == 0)
            {
                _effectsMask.SetState(AIWorldStateKey.TargetIsDead, true);
                _effectsValues.SetState(AIWorldStateKey.TargetIsDead, true);
            }
        }

        public override bool CheckProceduralPrecondition(IAIContext context)
        {
            if (context?.CurrentTarget == null || context.CurrentTarget.IsDead) return false;
            if (context.DistanceToTarget < minRange || context.DistanceToTarget > maxRange) return false;
            return context.CanCastBossSkill(skillIndex);
        }

        public override void Enter(IAIContext context)
        {
            base.Enter(context);
            if (context?.EntityInstance == null || context.CurrentTarget == null) return;

            context.EntityController?.StopMove();
            context.EntityInstance.CancelQueuedAttack();
            context.EntityInstance.UseSkill(skillIndex, context.CurrentTarget.Transform.gameObject);
        }

        public override ActionStatus OnUpdate(IAIContext context, float deltaTime)
        {
            if (context?.EntityInstance == null) return ActionStatus.Failure;
            return IsBusy(context.EntityInstance) ? ActionStatus.Running : ActionStatus.Success;
        }

        public override bool BlocksReplan(IAIContext context)
        {
            return context?.EntityInstance != null && IsBusy(context.EntityInstance);
        }

        /// <summary>Đang tụ lực hoặc thu thế. Lúc bay trong cú nhảy, cast đã kết thúc nhưng actor còn bị khóa hành động.</summary>
        private static bool IsBusy(HeroInstance entity) => entity.IsCasting || !entity.Status.CanAct;
    }
}
