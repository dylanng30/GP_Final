using Dylanng;
using Game.Combat;
using Game.Combat.Abilities;
using Game.Combat.Abilities.Events;
using Game.Events;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using Game.VFXs;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>Âm thanh quanh hero đang điều khiển: bước chân, nhảy, đổi hero, khóa mục tiêu, skill hồi xong.</summary>
    public sealed class PlayerAudio : MonoBehaviour
    {
        private const float StrideLength = 1.9f;
        private const float MoveThreshold = 0.1f;

        private readonly AbilitySO[] _trackedAbilities = new AbilitySO[AbilitySlot.Count];
        private readonly bool[] _wasReady = new bool[AbilitySlot.Count];
        private StrideCounter _stride;
        private HeroInstance _hero;
        private HeroFormSwitcher _form;
        private bool _isGliding;
        private string _activeHeroId;

        private void OnEnable()
        {
            EventBus.Subscribe<ActiveHeroChangedEvent>(OnActiveHeroChanged);
            EventBus.Subscribe<LockOnChangedEvent>(OnLockOnChanged);
            EventBus.Subscribe<HeroJumpedEvent>(OnHeroJumped);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ActiveHeroChangedEvent>(OnActiveHeroChanged);
            EventBus.Unsubscribe<LockOnChangedEvent>(OnLockOnChanged);
            EventBus.Unsubscribe<HeroJumpedEvent>(OnHeroJumped);
        }

        private void Update()
        {
            HeroInstance hero = ServiceLocator.Get<PartyCombatManager>()?.GetActiveHero();
            if (hero != _hero) Track(hero);
            if (_hero == null) return;

            UpdateFootsteps();
            UpdateSkillReady();
        }

        private void Track(HeroInstance hero)
        {
            _hero = hero;
            _form = hero != null ? hero.GetComponent<HeroFormSwitcher>() : null;
            // Người cá lướt trên sóng, không có bước chân.
            _isGliding = hero != null && hero.GetComponentInChildren<MermaidWaterSurfVFX>(true) != null;
            _stride = default;
            System.Array.Clear(_trackedAbilities, 0, _trackedAbilities.Length);
        }

        private void UpdateFootsteps()
        {
            // Dạng Cự Nhân có bước chân riêng, do StatusPresentation phát.
            bool isTransformed = _form != null && _form.IsTransformed;
            bool isWalking = !_isGliding && !isTransformed && !_hero.IsDead && _hero.IsGrounded && _hero.Status.CanMove
                             && _hero.CurrentMoveInput.sqrMagnitude > MoveThreshold * MoveThreshold;

            Vector3 feet = _hero.transform.position;
            if (_stride.Tick(feet, isWalking, StrideLength)) GameSound.Play(GroundSurface.ResolveStepKey(feet), feet);
        }

        private void UpdateSkillReady()
        {
            for (int slot = 0; slot < AbilitySlot.Count; slot++)
            {
                AbilitySO ability = _hero.GetAbility(slot);
                bool isReady = ability != null && _hero.GetSkillRemainingCooldown(slot) <= 0f && _hero.CurrentEnergy >= ability.EnergyCost;

                // Vừa đổi hero hoặc biến hình thì chỉ ghi nhận trạng thái, không báo.
                bool isSameAbility = ability == _trackedAbilities[slot];
                if (isSameAbility && isReady && !_wasReady[slot] && !_hero.IsDead)
                {
                    GameSound.Play2D(slot == AbilitySlot.Transform ? SoundKeys.UltimateReady : SoundKeys.SkillReady);
                }

                _trackedAbilities[slot] = ability;
                _wasReady[slot] = isReady;
            }
        }

        private void OnActiveHeroChanged(ActiveHeroChangedEvent evt)
        {
            bool isSwap = !string.IsNullOrEmpty(_activeHeroId) && _activeHeroId != evt.HeroId;
            _activeHeroId = evt.HeroId;
            if (isSwap) GameSound.Play2D(SoundKeys.HeroSwap);
        }

        private static void OnLockOnChanged(LockOnChangedEvent evt)
        {
            if (evt.Target != null) GameSound.Play2D(SoundKeys.LockOn);
        }

        private static void OnHeroJumped(HeroJumpedEvent evt)
        {
            if (evt.Hero != null) GameSound.Play(SoundKeys.Jump, evt.Hero.transform.position);
        }
    }
}
