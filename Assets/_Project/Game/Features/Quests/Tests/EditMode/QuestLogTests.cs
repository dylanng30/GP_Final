using System.Collections.Generic;
using System.Linq;
using Game.Data.Hero;
using NUnit.Framework;
using UnityEngine;

namespace Game.Quests.Tests
{
    public class QuestLogTests
    {
        private static QuestSO CreateQuest(string id, QuestCategory category, QuestStartMode mode, params QuestObjective[] objectives)
        {
            var quest = ScriptableObject.CreateInstance<QuestSO>();
            quest.QuestId = id;
            quest.Category = category;
            quest.StartMode = mode;
            quest.Objectives = objectives.ToList();
            return quest;
        }

        private static QuestObjective Kill(string enemyId, int required, int stage = 0, string location = null) => new QuestObjective
        {
            Type = ObjectiveType.Kill, TargetId = enemyId, Required = required, Stage = stage, LocationId = location
        };

        private static QuestSignal KillSignal(string enemyId, params string[] locations) =>
            new QuestSignal(QuestSignalType.Kill, enemyId) { Locations = locations };

        private static QuestLog CreateLog(QuestSaveData data, float roll, params QuestSO[] quests)
        {
            var log = new QuestLog(quests, data, () => roll);
            log.Refresh();
            return log;
        }

        private static QuestLog CreateLog(params QuestSO[] quests) => CreateLog(new QuestSaveData(), 0f, quests);

        [Test]
        public void Kill_BeforeAccepting_DoesNotCount()
        {
            QuestSO quest = CreateQuest("A", QuestCategory.Side, QuestStartMode.Npc, Kill("CRAB", 1));
            QuestLog log = CreateLog(quest);

            log.Raise(KillSignal("CRAB"));
            log.TryAccept(quest);

            Assert.That(log.GetState(quest), Is.EqualTo(QuestState.Active));
            log.Raise(KillSignal("CRAB"));
            Assert.That(log.GetState(quest), Is.EqualTo(QuestState.Completed));
        }

        [Test]
        public void Kill_OutsideRequiredLocation_DoesNotCount()
        {
            QuestSO quest = CreateQuest("A", QuestCategory.Main, QuestStartMode.Auto, Kill("CRAB", 1, location: "WEST"));
            QuestLog log = CreateLog(quest);

            log.Raise(KillSignal("CRAB", "EAST"));
            Assert.That(log.GetState(quest), Is.EqualTo(QuestState.Active));

            log.Raise(KillSignal("CRAB", "WEST"));
            Assert.That(log.GetState(quest), Is.EqualTo(QuestState.Completed));
        }

        [Test]
        public void Stages_AdvanceInOrder_OneSignalPerStage()
        {
            QuestSO quest = CreateQuest("A", QuestCategory.Main, QuestStartMode.Auto, Kill("CRAB", 1), Kill("CRAB", 1, stage: 1));
            QuestLog log = CreateLog(quest);

            log.Raise(KillSignal("CRAB"));

            Assert.That(log.GetCurrentStage(quest), Is.EqualTo(1));
            Assert.That(log.GetState(quest), Is.EqualTo(QuestState.Active));
        }

        [Test]
        public void RequiredElement_IsIgnored_WhenPartyHasNone()
        {
            QuestObjective objective = Kill("TURTLE", 2);
            objective.Elements.Add(GameElement.Water);
            QuestSO quest = CreateQuest("A", QuestCategory.Main, QuestStartMode.Auto, objective);
            QuestLog log = CreateLog(quest);
            QuestSignal signal = KillSignal("TURTLE");
            signal.Element = GameElement.Fire;

            signal.PartyElements = new[] { GameElement.Fire, GameElement.Water };
            log.Raise(signal);
            Assert.That(log.GetProgress(quest).Objectives[0].Count, Is.Zero);

            signal.PartyElements = new[] { GameElement.Fire };
            log.Raise(signal);
            Assert.That(log.GetProgress(quest).Objectives[0].Count, Is.EqualTo(1));
        }

        [Test]
        public void TurnIn_GrantsRewardOnce_WithFinishedOptionals()
        {
            var noDamage = new QuestObjective { Type = ObjectiveType.NoDamage, Optional = true, Reward = new QuestReward { Gold = 50 } };
            var noDeath = new QuestObjective { Type = ObjectiveType.NoDeath, Optional = true, Reward = new QuestReward { Gold = 7 } };
            QuestSO quest = CreateQuest("A", QuestCategory.Main, QuestStartMode.Auto, Kill("CRAB", 1), noDamage, noDeath);
            quest.TurnInNpcId = "NPC";
            quest.Reward = new QuestReward { Gold = 100 };
            QuestLog log = CreateLog(quest);

            log.Raise(new QuestSignal(QuestSignalType.HeroDied));
            log.Raise(KillSignal("CRAB"));
            Assert.That(log.GetNpcMarker("NPC", out _), Is.EqualTo(NpcMarker.TurnIn));
            Assert.That(log.Data.Gold, Is.Zero);

            Assert.That(log.TryTurnIn(quest), Is.True);
            Assert.That(log.TryTurnIn(quest), Is.False);
            Assert.That(log.Data.Gold, Is.EqualTo(150));
        }

        [Test]
        public void TimeLimit_Fails_AndCanBeAcceptedAgain()
        {
            QuestSO quest = CreateQuest("A", QuestCategory.Side, QuestStartMode.Npc, Kill("CRAB", 2));
            quest.TimeLimit = 10f;
            QuestLog log = CreateLog(quest);
            int failed = 0;
            log.Failed += _ => failed++;

            log.TryAccept(quest);
            log.Raise(KillSignal("CRAB"));
            log.Tick(11f, new string[0]);

            Assert.That(failed, Is.EqualTo(1));
            Assert.That(log.TryAccept(quest), Is.True);
            Assert.That(log.GetProgress(quest).Objectives[0].Count, Is.Zero);
        }

        [Test]
        public void SideQuests_AreLimited()
        {
            QuestSO[] quests = Enumerable.Range(0, QuestLog.MaxActiveSideQuests + 1)
                .Select(i => CreateQuest("S" + i, QuestCategory.Side, QuestStartMode.Npc, Kill("CRAB", 1))).ToArray();
            QuestLog log = CreateLog(quests);

            Assert.That(quests.Count(log.TryAccept), Is.EqualTo(QuestLog.MaxActiveSideQuests));
        }

        [Test]
        public void Drop_IsGuaranteed_AfterTwoMisses()
        {
            var gear = new QuestObjective { Type = ObjectiveType.CollectDrop, TargetId = "TURTLE", DropChance = 0.5f, DropPity = 2, Required = 2 };
            QuestSO quest = CreateQuest("A", QuestCategory.Main, QuestStartMode.Auto, gear);
            QuestLog log = CreateLog(new QuestSaveData(), 0.99f, quest);

            for (int i = 0; i < 3; i++) log.Raise(KillSignal("TURTLE"));

            Assert.That(log.GetProgress(quest).Objectives[0].Count, Is.EqualTo(1));
        }

        [Test]
        public void Interactable_CountsOncePerKey()
        {
            var light = new QuestObjective { Type = ObjectiveType.Interact, TargetId = "LIGHT", Required = 2 };
            QuestSO quest = CreateQuest("A", QuestCategory.Main, QuestStartMode.Auto, light);
            QuestLog log = CreateLog(quest);

            log.Raise(new QuestSignal(QuestSignalType.Interact, "LIGHT") { Key = "1" });
            log.Raise(new QuestSignal(QuestSignalType.Interact, "LIGHT") { Key = "1" });

            Assert.That(log.GetProgress(quest).Objectives[0].Count, Is.EqualTo(1));
            Assert.That(log.IsInteractableNeeded("LIGHT", "1"), Is.False);
            Assert.That(log.IsInteractableNeeded("LIGHT", "2"), Is.True);
        }

        [Test]
        public void Progress_SurvivesJsonRoundTrip()
        {
            QuestSO quest = CreateQuest("A", QuestCategory.Main, QuestStartMode.Auto, Kill("CRAB", 3));
            QuestLog log = CreateLog(quest);
            log.Raise(KillSignal("CRAB"));

            var loaded = JsonUtility.FromJson<QuestSaveData>(JsonUtility.ToJson(log.Data));
            QuestLog restored = CreateLog(loaded, 0f, quest);

            Assert.That(restored.GetState(quest), Is.EqualTo(QuestState.Active));
            Assert.That(restored.GetProgress(quest).Objectives[0].Count, Is.EqualTo(1));
        }

        [Test]
        public void Gate_OpensWithItsQuest()
        {
            QuestSO quest = CreateQuest("A", QuestCategory.Main, QuestStartMode.Auto, Kill("CRAB", 1));
            quest.GatesOpenedOnComplete = new List<string> { "G" };
            QuestLog log = CreateLog(quest);

            Assert.That(log.IsGateOpen("G"), Is.False);
            log.Raise(KillSignal("CRAB"));
            Assert.That(log.IsGateOpen("G"), Is.True);
        }
    }
}
