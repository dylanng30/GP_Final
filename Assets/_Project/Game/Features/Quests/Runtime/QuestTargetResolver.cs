using System.Collections.Generic;
using System.Linq;
using Game.Monster;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Nơi người chơi cần tới, và khoảng cách coi như đã tới.</summary>
    public readonly struct QuestTarget
    {
        private const float DefaultStopDistance = 1.8f;
        private const float EnemyStopDistance = 6f;

        public readonly Vector3 Position;
        public readonly float StopDistance;

        private QuestTarget(Vector3 position, float stopDistance)
        {
            Position = position;
            StopDistance = stopDistance;
        }

        public static QuestTarget Point(Vector3 position) => new QuestTarget(position, DefaultStopDistance);

        /// <summary>Dừng ngoài tầm đánh để người chơi tự vào trận.</summary>
        public static QuestTarget Enemy(MonsterInstance monster) => new QuestTarget(monster.transform.position, EnemyStopDistance);
    }

    /// <summary>Tìm nơi cần tới của một nhiệm vụ ở thời điểm hiện tại.</summary>
    public static class QuestTargetResolver
    {
        public static bool TryResolve(QuestManager quests, QuestSO quest, Vector3 from, out QuestTarget target)
        {
            target = default;
            switch (quests.Log.GetState(quest))
            {
                case QuestState.Available:
                    string start = quest.StartMode == QuestStartMode.Npc ? quest.GiverNpcId : quest.StartLocationIds.FirstOrDefault();
                    return TryFindPlace(start, out target);
                case QuestState.ReadyToTurnIn:
                    return TryFindPlace(quest.TurnInNpcId, out target);
                case QuestState.Active:
                    return TryResolveObjectives(quests, quest, from, out target);
                default:
                    return false;
            }
        }

        /// <summary>Các mục tiêu song song: theo thứ tự khai báo, nơi còn bị cổng chặn chỉ chọn khi không còn nơi nào khác.</summary>
        private static bool TryResolveObjectives(QuestManager quests, QuestSO quest, Vector3 from, out QuestTarget target)
        {
            var candidates = new List<QuestTarget>();
            foreach (var (objective, _) in quests.Log.GetCurrentObjectives(quest))
            {
                if (!objective.Optional && TryResolveObjective(quests, objective, from, out QuestTarget found)) candidates.Add(found);
            }

            target = candidates.OrderBy(candidate => FindBlockingGate(candidate.Position) != null).FirstOrDefault();
            return candidates.Count > 0;
        }

        public static QuestGate FindBlockingGate(Vector3 position) => QuestWorld.Gates.Find(gate => gate.Blocks(position));

        private static bool TryResolveObjective(QuestManager quests, QuestObjective objective, Vector3 from, out QuestTarget target)
        {
            switch (objective.Type)
            {
                case ObjectiveType.Reach:
                case ObjectiveType.Talk:
                    return TryFindPlace(objective.TargetId, out target);

                case ObjectiveType.Survive:
                    return TryFindPlace(objective.LocationId, out target);

                case ObjectiveType.Interact:
                    QuestInteractable item = Nearest(QuestWorld.Objects.Where(candidate =>
                        candidate.TargetId == objective.TargetId && candidate.CanInteract), candidate => candidate.Position, from);
                    target = item != null ? QuestTarget.Point(item.Position) : default;
                    return item != null;

                case ObjectiveType.Kill:
                case ObjectiveType.CollectDrop:
                case ObjectiveType.TargetEnemy:
                case ObjectiveType.OvercomeHit:
                case ObjectiveType.SwitchHero:
                    return TryFindEnemy(quests, objective, from, out target);

                default:
                    target = default;
                    return false;
            }
        }

        /// <summary>Quái còn sống gần nhất, nếu đang chờ hồi sinh thì tới khu vực của nó.</summary>
        private static bool TryFindEnemy(QuestManager quests, QuestObjective objective, Vector3 from, out QuestTarget target)
        {
            QuestLocation area = QuestWorld.Locations.Find(location => location.LocationId == objective.LocationId);
            List<MonsterInstance> matches = quests.Monsters.Where(monster => monster != null
                && (string.IsNullOrEmpty(objective.TargetId) || monster.EnemyId == objective.TargetId)
                && (area == null || area.Contains(monster.SpawnPosition))).ToList();

            MonsterInstance alive = Nearest(matches.Where(monster => monster.IsAlive), monster => monster.transform.position, from);
            if (alive != null)
            {
                target = QuestTarget.Enemy(alive);
                return true;
            }

            MonsterInstance respawning = Nearest(matches, monster => monster.SpawnPosition, from);
            target = respawning != null ? QuestTarget.Point(respawning.SpawnPosition) : default;
            return respawning != null;
        }

        private static bool TryFindPlace(string id, out QuestTarget target)
        {
            QuestNpc npc = QuestWorld.Npcs.Find(candidate => candidate.NpcId == id);
            QuestLocation location = QuestWorld.Locations.Find(candidate => candidate.LocationId == id);
            target = npc != null ? QuestTarget.Point(npc.Position)
                : location != null ? QuestTarget.Point(location.transform.position)
                : default;
            return npc != null || location != null;
        }

        private static T Nearest<T>(IEnumerable<T> items, System.Func<T, Vector3> position, Vector3 from) where T : class =>
            items.OrderBy(item => (position(item) - from).sqrMagnitude).FirstOrDefault();
    }
}
