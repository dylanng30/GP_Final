using System;
using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Combat;
using Game.Combat.Abilities.Events;
using Game.Combat.Domain;
using Game.Data.GameMode;
using Game.Data.Hero;
using Game.Events;
using Game.Gameplay.Entities;
using Game.Managers;
using Game.Monster;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Dịch sự kiện của combat và đội hình thành <see cref="QuestSignal"/>.</summary>
    public sealed class QuestSignalSource : IDisposable
    {
        // Nhiệm vụ gọi chiêu mạnh nhất của hero là "chiêu cuối", tức Kỹ năng 2.
        // Sát thương của nó có thể tới sau lúc tung một chút (bay, nổ chậm, nhiều nhịp).
        private const float UltimateKillWindow = 4f;

        private readonly QuestManager _quests;
        private readonly List<string> _hitLocations = new List<string>();
        private readonly Dictionary<GameObject, float> _ultimateTimes = new Dictionary<GameObject, float>();
        private string _activeHeroId;

        public QuestSignalSource(QuestManager quests)
        {
            _quests = quests;
            EventBus.Subscribe<DamageDealtEvent>(OnDamageDealt);
            EventBus.Subscribe<AbilityExecutedEvent>(OnAbilityExecuted);
            EventBus.Subscribe<ActiveHeroChangedEvent>(OnActiveHeroChanged);
            EventBus.Subscribe<ActorDiedEvent>(OnActorDied);
        }

        public void Dispose()
        {
            EventBus.Unsubscribe<DamageDealtEvent>(OnDamageDealt);
            EventBus.Unsubscribe<AbilityExecutedEvent>(OnAbilityExecuted);
            EventBus.Unsubscribe<ActiveHeroChangedEvent>(OnActiveHeroChanged);
            EventBus.Unsubscribe<ActorDiedEvent>(OnActorDied);
        }

        public void PollSynergy()
        {
            var synergy = ServiceLocator.Get<PartySynergyService>();
            if (synergy != null && synergy.ActiveLinks.Count > 0) _quests.Log.Raise(new QuestSignal(QuestSignalType.PartySynergy));
        }

        /// <summary>
        /// CombatResolver trừ máu trước rồi mới phát event này, nên đòn kết liễu là đòn có mục tiêu đã chết.
        /// Lấy từ đây thay vì ActorDiedEvent vì cần biết hệ của đòn.
        /// </summary>
        private void OnDamageDealt(DamageDealtEvent evt)
        {
            if (IsPartyHero(evt.Target))
            {
                _quests.Log.Raise(new QuestSignal(QuestSignalType.DamageTaken));
                return;
            }
            if (!evt.Target.TryGetComponent(out MonsterInstance monster)) return;

            var actor = evt.Target.GetComponent<HeroInstance>();
            QuestManager.CollectLocations(evt.Target.transform.position, _hitLocations);

            var signal = new QuestSignal(QuestSignalType.OvercomeHit, monster.EnemyId)
            {
                Locations = _hitLocations,
                Element = evt.Element,
                PartyElements = _quests.Party.ActiveHeroes.Where(hero => hero != null).Select(hero => hero.Element).ToList(),
                IsOvercoming = evt.Relation == ElementRelation.Overcomes || !CanPartyOvercome(actor.Element)
            };
            if (signal.IsOvercoming) _quests.Log.Raise(signal);
            if (!actor.IsDead) return;

            signal.Type = QuestSignalType.Kill;
            signal.ByUltimate = evt.Caster != null && _ultimateTimes.TryGetValue(evt.Caster, out float time)
                                                   && Time.time - time <= UltimateKillWindow;
            _quests.Log.Raise(signal);
        }

        /// <summary>Đội không có hệ khắc thì đòn nào cũng tính là khắc hệ, để nhiệm vụ không bị kẹt.</summary>
        private bool CanPartyOvercome(GameElement target)
        {
            var resolver = ServiceLocator.Get<CombatResolver>();
            return _quests.Party.ActiveHeroes.Any(hero =>
                hero != null && resolver.GetRelation(hero.Element, target) == ElementRelation.Overcomes);
        }

        private void OnAbilityExecuted(AbilityExecutedEvent evt)
        {
            if (!IsPartyHero(evt.Caster) || evt.Ability != evt.Caster.GetComponent<HeroInstance>().GetAbility(AbilitySlot.Skill2)) return;

            _ultimateTimes[evt.Caster] = Time.time;
            _quests.Log.Raise(new QuestSignal(QuestSignalType.UseUltimate));
        }

        private void OnActiveHeroChanged(ActiveHeroChangedEvent evt)
        {
            bool isSwitch = _activeHeroId != null && _activeHeroId != evt.HeroId;
            _activeHeroId = evt.HeroId;

            var gameMode = ServiceLocator.Get<GameModeManager>();
            if (isSwitch && gameMode != null && gameMode.CurrentMode == GameModeType.Combat)
            {
                _quests.Log.Raise(new QuestSignal(QuestSignalType.SwitchHero));
            }
        }

        private void OnActorDied(ActorDiedEvent evt)
        {
            if (IsPartyHero(evt.Actor)) _quests.Log.Raise(new QuestSignal(QuestSignalType.HeroDied));
        }

        private bool IsPartyHero(GameObject actor) =>
            actor != null && _quests.Party.ActiveHeroes.Any(hero => hero != null && hero.gameObject == actor);
    }
}
