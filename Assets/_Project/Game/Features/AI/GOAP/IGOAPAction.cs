using Game.Gameplay.AI.Core;

namespace Game.Gameplay.AI.GOAP
{
    public enum ActionStatus
    {
        Running,
        Success,
        Failure
    }
    
    public interface IGOAPAction
    {
        string ActionName { get; }
        float Cost { get; }
        
        AIWorldState PreconditionsMask { get; }
        AIWorldState PreconditionsValues { get; }
        
        AIWorldState EffectsMask { get; }
        AIWorldState EffectsValues { get; }
        
        bool CheckProceduralPrecondition(IAIContext context);
        float CalculateDynamicCost(IAIContext context);

        /// <summary>Đang ở giữa một hành động không được bỏ dở (tung skill): AI chưa lập kế hoạch mới.</summary>
        bool BlocksReplan(IAIContext context);

        void Enter(IAIContext context);
        ActionStatus OnUpdate(IAIContext context, float deltaTime);
        void Exit(IAIContext context);
    }
}
