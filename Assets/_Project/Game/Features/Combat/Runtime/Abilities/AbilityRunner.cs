using System.Collections.Generic;
using Dylanng;
using Game.Combat.Abilities;
using Game.Combat.Abilities.States;
using Game.Combat.Domain;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Thứ tự slot trong danh sách skill của hero. Mỗi hero có 2 chiêu, slot thứ ba là nút biến hình,
    /// chỉ hero Kim có. Hero khác để trống slot này, UI tự ẩn nút.
    /// </summary>
    public static class AbilitySlot
    {
        public const int Skill1 = 0;
        public const int Skill2 = 1;
        public const int Transform = 2;
        public const int Count = 3;
    }

    /// <summary>
    /// Quản lý slot skill: điều kiện dùng, cooldown, tiêu hao Nộ và trạng thái đang cast.
    /// Một slot có thể bị thay tạm bằng skill khác (ví dụ khi biến hình). Cooldown tính theo từng skill,
    /// nên skill gốc vẫn hồi trong lúc bị thay, còn skill thay thế có cooldown riêng.
    /// </summary>
    public sealed class AbilityRunner
    {
        private readonly MonoBehaviourBase _owner;
        private readonly IReadOnlyList<AbilitySO> _abilities;
        private readonly EnergyPool _energy;
        private readonly StateMachine _stateMachine = new StateMachine();
        private readonly Dictionary<AbilitySO, float> _readyTimes = new Dictionary<AbilitySO, float>();
        private readonly AbilitySO[] _overrides = new AbilitySO[AbilitySlot.Count];

        private AbilityCastState _activeCast;
        private int _level = 1;

        public bool IsCasting => _activeCast != null && !_activeCast.IsFinished;
        public bool IsMovementLocked => IsCasting && _activeCast.LocksMovement;

        public AbilityRunner(MonoBehaviourBase owner, IReadOnlyList<AbilitySO> abilities, EnergyPool energy)
        {
            _owner = owner;
            _abilities = abilities;
            _energy = energy;
        }

        public void SetLevel(int level)
        {
            _level = level;
        }

        public AbilitySO Get(int slot)
        {
            if (slot >= 0 && slot < _overrides.Length && _overrides[slot] != null) return _overrides[slot];
            return _abilities != null && slot >= 0 && slot < _abilities.Count ? _abilities[slot] : null;
        }

        /// <summary>
        /// Thay skill ở các slot theo thứ tự AbilitySlot. Phần tử null, hoặc cả danh sách null,
        /// nghĩa là slot đó dùng lại skill gốc. Skill đang cast không bị ngắt.
        /// </summary>
        public void SetOverrides(IReadOnlyList<AbilitySO> overrides)
        {
            for (int slot = 0; slot < _overrides.Length; slot++)
            {
                _overrides[slot] = overrides != null && slot < overrides.Count ? overrides[slot] : null;
            }
        }

        public bool IsUnlocked(int slot)
        {
            AbilitySO ability = Get(slot);
            return ability != null && _level >= ability.UnlockLevel;
        }

        public float GetRemainingCooldown(int slot)
        {
            AbilitySO ability = Get(slot);
            if (ability == null) return 0f;
            return _readyTimes.TryGetValue(ability, out float readyTime) ? Mathf.Max(0f, readyTime - Time.time) : 0f;
        }

        public bool CanUse(int slot)
        {
            if (!IsUnlocked(slot) || IsCasting || GetRemainingCooldown(slot) > 0f) return false;
            return _energy.CanSpend(Get(slot).EnergyCost);
        }

        public bool TryUse(int slot, GameObject target, Vector3 point)
        {
            if (!CanUse(slot)) return false;

            AbilitySO ability = Get(slot);
            _energy.TrySpend(ability.EnergyCost);
            _readyTimes[ability] = Time.time + ability.Cooldown;

            var context = new AbilityContext(_owner.gameObject, target, point, ability.Element, ability);
            _activeCast = new AbilityCastState(_owner, ability, context);
            _stateMachine.TransitionTo(_activeCast);
            return true;
        }

        /// <summary>Ngắt skill đang cast, ví dụ khi bị khống chế.</summary>
        public void Interrupt()
        {
            _activeCast?.Cancel();
        }

        public void Tick()
        {
            _stateMachine.Update();
        }

        public void OnAnimationTransition()
        {
            _stateMachine.OnAnimationTransitionEvent();
        }

        public void OnAnimationEnter()
        {
            _stateMachine.OnAnimationEnterEvent();
        }

        public void OnAnimationExit()
        {
            _stateMachine.OnAnimationExitEvent();
        }
    }
}
