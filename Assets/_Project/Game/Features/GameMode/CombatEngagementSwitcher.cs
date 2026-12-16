using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Combat;
using Game.Combat.Abilities.Events;
using Game.Data.GameMode;
using Game.Events;
using Game.Gameplay.Entities;
using Game.Managers;
using Game.Managers.Party;
using Game.UIs.Screens.CombatHUD;
using Game.UIs.Screens.Explore;
using UnityEngine;

namespace Game.Gameplay.GameModeStates
{
    /// <summary>
    /// Tự chuyển giữa khám phá và chiến đấu. Cả đội đánh trúng quái hoặc bị quái đánh thì vào chiến đấu.
    /// Khi không còn quái sống nào quanh đội (đi xa hoặc đã diệt hết) một lúc thì về khám phá.
    /// </summary>
    public sealed class CombatEngagementSwitcher : MonoBehaviour
    {
        // Phải lớn hơn tầm phát hiện của quái và boss (16) để không rời chiến đấu khi đang bị đuổi.
        private const float DisengageDistance = 18f;
        private const float DisengageDelay = 2f;
        private const float ScanInterval = 0.25f;

        private float _scanTimer;
        private float _clearTime;

        private void OnEnable()
        {
            EventBus.Subscribe<DamageDealtEvent>(OnDamageDealt);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DamageDealtEvent>(OnDamageDealt);
        }

        private void OnDamageDealt(DamageDealtEvent evt)
        {
            // Sát thương theo thời gian còn sót lại sau khi bỏ chạy không tính là giao chiến.
            if (evt.IsPeriodic || evt.Caster == null || evt.Target == null) return;

            IReadOnlyList<HeroInstance> party = ServiceLocator.Get<PartyCombatManager>()?.ActiveHeroes;
            if (party == null || IsInParty(party, evt.Caster) == IsInParty(party, evt.Target)) return;

            _clearTime = 0f;
            SwitchTo(GameModeType.Combat);
        }

        private void Update()
        {
            _scanTimer -= Time.deltaTime;
            if (_scanTimer > 0f) return;
            _scanTimer = ScanInterval;

            var gameMode = ServiceLocator.Get<GameModeManager>();
            if (gameMode == null || gameMode.CurrentMode != GameModeType.Combat) return;

            _clearTime = IsEnemyNearParty() ? 0f : _clearTime + ScanInterval;
            if (_clearTime < DisengageDelay) return;

            _clearTime = 0f;
            SwitchTo(GameModeType.Explore);
        }

        /// <summary>Không chuyển khi đang mở màn hình khác như Shop hay Heros, để không đóng mất màn hình của người chơi.</summary>
        private static void SwitchTo(GameModeType mode)
        {
            var gameMode = ServiceLocator.Get<GameModeManager>();
            if (gameMode == null || gameMode.CurrentMode == mode) return;

            UIScreen screen = ServiceLocator.Get<UIManager>()?.CurrentScreen;
            if (!(screen is Screen_ExploreHUD) && !(screen is Screen_CombatHUD)) return;

            EventBus.Publish(new SwitchGameModeEvent(mode));
        }

        private static bool IsEnemyNearParty()
        {
            IReadOnlyList<HeroInstance> party = ServiceLocator.Get<PartyCombatManager>()?.ActiveHeroes;
            return party != null && party.Any(hero => hero != null && !hero.IsDead && HasEnemyAround(hero));
        }

        private static bool HasEnemyAround(HeroInstance hero)
        {
            LayerMask mask = TargetQuery.GetEnemyMask(hero.gameObject);
            return mask.value != 0
                   && TargetQuery.FindNearest(hero.transform.position, DisengageDistance, mask, hero.transform) != null;
        }

        private static bool IsInParty(IReadOnlyList<HeroInstance> party, GameObject actor)
        {
            return party.Any(hero => hero != null && hero.gameObject == actor);
        }
    }
}
