using System;
using System.Linq;
using Game.Data.Hero;
using NUnit.Framework;
using UnityEditor;

namespace Game.Quests.Tests
{
    /// <summary>Kiểm tra dữ liệu thật: đi hết được mọi nhiệm vụ theo đúng thứ tự, không có id sai làm kẹt chuỗi.</summary>
    public class QuestDatabaseTests
    {
        private const string DatabasePath = "Assets/_Project/Game/Features/Quests/Data/QuestDatabase.asset";
        private const int MaxSteps = 100;

        private static QuestDatabaseSO LoadDatabase() => AssetDatabase.LoadAssetAtPath<QuestDatabaseSO>(DatabasePath);

        [Test]
        public void References_AreValid()
        {
            QuestDatabaseSO database = LoadDatabase();
            string[] ids = database.Quests.Select(quest => quest.QuestId).ToArray();
            Assert.That(ids, Is.Unique);

            foreach (QuestSO quest in database.Quests)
            {
                Assert.That(quest.Prerequisites, Is.SubsetOf(ids), quest.QuestId);
                if (quest.StartMode == QuestStartMode.Npc) Assert.That(database.FindNpc(quest.GiverNpcId), Is.Not.Null, quest.QuestId);
                if (!string.IsNullOrEmpty(quest.TurnInNpcId)) Assert.That(database.FindNpc(quest.TurnInNpcId), Is.Not.Null, quest.QuestId);
                if (quest.StartMode == QuestStartMode.Location) Assert.That(quest.StartLocationIds, Is.Not.Empty, quest.QuestId);

                foreach (QuestObjective talk in quest.Objectives.Where(objective => objective.Type == ObjectiveType.Talk))
                {
                    Assert.That(database.FindNpc(talk.TargetId), Is.Not.Null, quest.QuestId);
                }
                foreach (DialogueLine line in quest.OfferDialogue.Concat(quest.ActiveDialogue).Concat(quest.TurnInDialogue)
                             .Concat(quest.Objectives.SelectMany(objective => objective.Dialogue)))
                {
                    Assert.That(line.Text, Is.Not.Empty, quest.QuestId);
                    if (!string.IsNullOrEmpty(line.SpeakerId)) Assert.That(database.FindNpc(line.SpeakerId), Is.Not.Null, line.SpeakerId);
                }
            }
        }

        [Test]
        public void AllQuests_CanBeFinished_InOrder()
        {
            QuestDatabaseSO database = LoadDatabase();
            var log = new QuestLog(database.Quests, new QuestSaveData(), () => 0f);
            log.Refresh();

            foreach (QuestSO quest in database.Quests) Finish(log, quest);

            Assert.That(database.Quests.All(quest => log.GetState(quest) == QuestState.Completed));
            Assert.That(log.HasFlag("demo_complete"));
            foreach (string gate in new[] { "G1", "G2", "G3", "G4", "G5" }) Assert.That(log.IsGateOpen(gate), gate);
        }

        /// <summary>Bảng mục 5 của tài liệu: biểu tượng trên đầu NPC ở từng mốc.</summary>
        [Test]
        public void NpcMarkers_FollowDesignTable()
        {
            QuestDatabaseSO database = LoadDatabase();
            var log = new QuestLog(database.Quests, new QuestSaveData(), () => 0f);
            log.Refresh();

            AssertMarkers(log, "N001:Talk:Q001");
            FinishObjectives(log, log.Find("Q001"));
            AssertMarkers(log, "N001:TurnIn:Q001");
            Finish(log, log.Find("Q001"));
            AssertMarkers(log, "N002:Offer:SQ001", "N004:Offer:SQ002");
            Finish(log, log.Find("SQ001"));
            Finish(log, log.Find("SQ002"));
            Finish(log, log.Find("Q002"));
            AssertMarkers(log, "N004:Offer:Q003");
            Finish(log, log.Find("Q003"));
            AssertMarkers(log, "N002:Offer:SQ003");
            Finish(log, log.Find("SQ003"));
            Finish(log, log.Find("Q004"));
            AssertMarkers(log, "N001:TurnIn:Q005");
            Finish(log, log.Find("Q005"));
            AssertMarkers(log, "N003:Offer:SQ004", "N005:Offer:Q006");
            log.TryAccept(log.Find("SQ004"));
            AssertMarkers(log, "N005:Talk:SQ004");
            Finish(log, log.Find("SQ004"));
            Finish(log, log.Find("Q006"));
            Finish(log, log.Find("Q007"));
            AssertMarkers(log, "N005:Offer:SQ005");
            Finish(log, log.Find("SQ005"));
            AssertMarkers(log, "N005:Offer:SQ006");
            Finish(log, log.Find("SQ006"));
            Finish(log, log.Find("Q008"));
            Finish(log, log.Find("Q009"));
            FinishObjectives(log, log.Find("Q010"));
            AssertMarkers(log, "N001:TurnIn:Q010");
        }

        private static void AssertMarkers(QuestLog log, params string[] expected)
        {
            string[] actual = new[] { "N001", "N002", "N003", "N004", "N005" }
                .Select(npc => $"{npc}:{log.GetNpcMarker(npc, out QuestSO quest)}:{(quest != null ? quest.QuestId : null)}")
                .Where(entry => !entry.Contains("None")).ToArray();
            Assert.That(actual, Is.EqualTo(expected));
        }

        private static void Finish(QuestLog log, QuestSO quest)
        {
            FinishObjectives(log, quest);
            if (log.GetState(quest) == QuestState.ReadyToTurnIn) log.TryTurnIn(quest);
            Assert.That(log.GetState(quest), Is.EqualTo(QuestState.Completed), quest.QuestId);
        }

        private static void FinishObjectives(QuestLog log, QuestSO quest)
        {
            if (quest.StartMode == QuestStartMode.Location) log.Raise(new QuestSignal(QuestSignalType.Reach, quest.StartLocationIds[0]));
            if (quest.StartMode == QuestStartMode.Npc && !log.IsRunning(quest)) Assert.That(log.TryAccept(quest), quest.QuestId);

            for (int step = 0; step < MaxSteps && log.GetState(quest) == QuestState.Active; step++)
            {
                QuestObjective objective = log.GetCurrentObjectives(quest).First(entry => !entry.Objective.Optional).Objective;
                if (objective.Type == ObjectiveType.Survive) log.Tick(objective.Required + 1f, new[] { objective.LocationId });
                else log.Raise(CreateSignal(objective, step));
            }
        }

        private static QuestSignal CreateSignal(QuestObjective objective, int step)
        {
            QuestSignalType type = objective.Type == ObjectiveType.CollectDrop
                ? QuestSignalType.Kill
                : (QuestSignalType)Enum.Parse(typeof(QuestSignalType), objective.Type.ToString());

            return new QuestSignal(type, objective.TargetId)
            {
                Key = objective.TargetId + step,
                Locations = new[] { objective.LocationId },
                Element = GameElement.Water
            };
        }
    }
}
