using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Quests
{
    /// <summary>
    /// Luật và tiến độ của mọi nhiệm vụ. Không biết gì về scene, UI hay cách lưu:
    /// game báo việc xảy ra qua <see cref="Raise"/> và <see cref="Tick"/>, kết quả phát ra bằng event.
    /// </summary>
    public sealed class QuestLog
    {
        public const int MaxActiveSideQuests = 3;

        private readonly List<QuestSO> _quests;
        private readonly Dictionary<string, QuestProgress> _progress = new Dictionary<string, QuestProgress>();
        private readonly Func<float> _random;

        public QuestSaveData Data { get; }

        public event Action<QuestSO> Started;
        public event Action<QuestSO> ReadyToTurnIn;
        public event Action<QuestSO, QuestReward> Completed;
        public event Action<QuestSO> Failed;
        public event Action<QuestSO, QuestObjective> ObjectiveCompleted;
        public event Action<string> FlagGranted;
        /// <summary>Tiến độ hoặc trạng thái đổi và cần lưu.</summary>
        public event Action Changed;

        public QuestLog(IEnumerable<QuestSO> quests, QuestSaveData data, Func<float> random)
        {
            _quests = quests.Where(quest => quest != null).ToList();
            _random = random;
            Data = data;

            foreach (QuestSO quest in _quests)
            {
                QuestProgress progress = data.Quests.Find(entry => entry.QuestId == quest.QuestId);
                if (progress == null)
                {
                    progress = new QuestProgress { QuestId = quest.QuestId };
                    data.Quests.Add(progress);
                }
                // Dữ liệu nhiệm vụ đã đổi số mục tiêu so với lúc lưu thì làm lại từ đầu lần nhận đó.
                if (progress.Objectives.Count != quest.Objectives.Count) ResetProgress(quest, progress);
                _progress[quest.QuestId] = progress;
            }
        }

        public IReadOnlyList<QuestSO> Quests => _quests;

        #region --- TRUY VẤN ---
        public QuestState GetState(QuestSO quest) => _progress[quest.QuestId].State;

        public QuestProgress GetProgress(QuestSO quest) => _progress[quest.QuestId];

        public QuestSO Find(string questId) => _quests.Find(quest => quest.QuestId == questId);

        public bool IsRunning(QuestSO quest) => GetState(quest) == QuestState.Active || GetState(quest) == QuestState.ReadyToTurnIn;

        public IEnumerable<QuestSO> RunningQuests => _quests.Where(IsRunning);

        /// <summary>Nhiệm vụ chính đang làm, hoặc nhiệm vụ chính đã mở mà chưa nhận.</summary>
        public QuestSO CurrentMainQuest => RunningQuests.FirstOrDefault(IsMain)
                                           ?? _quests.Find(quest => IsMain(quest) && GetState(quest) == QuestState.Available);

        private static bool IsMain(QuestSO quest) => quest.Category == QuestCategory.Main;

        public bool HasFlag(string flag) => Data.Flags.Contains(flag);

        /// <summary>Cổng không nhiệm vụ nào quản thì luôn mở.</summary>
        public bool IsGateOpen(string gateId)
        {
            bool isManaged = false;
            foreach (QuestSO quest in _quests)
            {
                bool onStart = quest.GatesOpenedOnStart.Contains(gateId);
                bool onComplete = quest.GatesOpenedOnComplete.Contains(gateId);
                if (!onStart && !onComplete) continue;

                isManaged = true;
                QuestState state = GetState(quest);
                if (state == QuestState.Completed || (onStart && state >= QuestState.Active)) return true;
            }
            return !isManaged;
        }

        /// <summary>Nhiệm vụ mở cổng này, để báo cho người chơi biết phải làm gì.</summary>
        public QuestSO FindGateQuest(string gateId) =>
            _quests.Find(quest => quest.GatesOpenedOnStart.Contains(gateId) || quest.GatesOpenedOnComplete.Contains(gateId));

        /// <summary>Stage nhỏ nhất còn mục tiêu bắt buộc chưa xong, int.MaxValue nếu đã xong hết.</summary>
        public int GetCurrentStage(QuestSO quest)
        {
            QuestProgress progress = GetProgress(quest);
            int stage = int.MaxValue;
            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                QuestObjective objective = quest.Objectives[i];
                if (!objective.Optional && !progress.Objectives[i].IsDone) stage = Math.Min(stage, objective.Stage);
            }
            return stage;
        }

        /// <summary>Mục tiêu đang làm: chưa xong, chưa hỏng và đã tới lượt.</summary>
        public IEnumerable<(QuestObjective Objective, ObjectiveProgress Progress)> GetCurrentObjectives(QuestSO quest)
        {
            if (!IsRunning(quest)) yield break;

            QuestProgress progress = GetProgress(quest);
            int stage = GetCurrentStage(quest);
            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                ObjectiveProgress state = progress.Objectives[i];
                if (!state.IsDone && !state.IsBroken && quest.Objectives[i].Stage <= stage) yield return (quest.Objectives[i], state);
            }
        }

        public QuestSO FindTurnInQuest(string npcId) => FirstMainFirst(quest =>
            GetState(quest) == QuestState.ReadyToTurnIn && quest.TurnInNpcId == npcId);

        public QuestSO FindOfferedQuest(string npcId) => FirstMainFirst(quest =>
            GetState(quest) == QuestState.Available && quest.StartMode == QuestStartMode.Npc && quest.GiverNpcId == npcId);

        public QuestSO FindTalkQuest(string npcId) => FirstMainFirst(quest => FindTalkObjective(quest, npcId) != null);

        public QuestObjective FindTalkObjective(QuestSO quest, string npcId) => GetCurrentObjectives(quest)
            .Select(entry => entry.Objective)
            .FirstOrDefault(objective => objective.Type == ObjectiveType.Talk && objective.TargetId == npcId);

        public NpcMarker GetNpcMarker(string npcId, out QuestSO quest)
        {
            if ((quest = FindTurnInQuest(npcId)) != null) return NpcMarker.TurnIn;
            if ((quest = FindTalkQuest(npcId)) != null) return NpcMarker.Talk;
            if ((quest = FindOfferedQuest(npcId)) != null) return NpcMarker.Offer;
            return NpcMarker.None;
        }

        /// <summary>Vật tương tác có đang được một mục tiêu cần và chưa dùng.</summary>
        public bool IsInteractableNeeded(string targetId, string key) => RunningQuests.Any(quest =>
            !GetProgress(quest).UsedKeys.Contains(key)
            && GetCurrentObjectives(quest).Any(entry => entry.Objective.Type == ObjectiveType.Interact && entry.Objective.TargetId == targetId));

        public bool IsInteractableUsed(string key) => _progress.Values.Any(progress => progress.UsedKeys.Contains(key));

        public float GetRemainingTime(QuestSO quest) =>
            quest.TimeLimit > 0f ? Math.Max(0f, quest.TimeLimit - GetProgress(quest).Elapsed) : 0f;

        private QuestSO FirstMainFirst(Func<QuestSO, bool> predicate) =>
            _quests.Where(predicate).OrderBy(quest => quest.Category == QuestCategory.Main ? 0 : 1).FirstOrDefault();
        #endregion

        #region --- NHẬN VÀ TRẢ ---
        /// <summary>Mở các nhiệm vụ đã đủ điều kiện và nhận những nhiệm vụ tự kích hoạt. Gọi một lần khi vào map.</summary>
        public void Refresh()
        {
            bool hasUnlocked = false;
            foreach (QuestSO quest in _quests)
            {
                if (GetState(quest) != QuestState.Locked || !quest.Prerequisites.All(IsCompleted)) continue;
                _progress[quest.QuestId].State = QuestState.Available;
                hasUnlocked = true;
            }
            if (hasUnlocked) Changed?.Invoke();

            foreach (QuestSO quest in _quests)
            {
                if (quest.StartMode == QuestStartMode.Auto) TryAccept(quest);
            }
        }

        private bool IsCompleted(string questId) =>
            _progress.TryGetValue(questId, out QuestProgress progress) && progress.State == QuestState.Completed;

        public bool CanAccept(QuestSO quest)
        {
            if (GetState(quest) != QuestState.Available) return false;

            int running = RunningQuests.Count(other => other.Category == quest.Category);
            return running < (quest.Category == QuestCategory.Main ? 1 : MaxActiveSideQuests);
        }

        public bool TryAccept(QuestSO quest)
        {
            if (!CanAccept(quest)) return false;

            QuestProgress progress = GetProgress(quest);
            ResetProgress(quest, progress);
            progress.State = QuestState.Active;
            Started?.Invoke(quest);
            Changed?.Invoke();
            Advance(quest);
            return true;
        }

        public bool TryTurnIn(QuestSO quest)
        {
            if (GetState(quest) != QuestState.ReadyToTurnIn) return false;

            Complete(quest);
            return true;
        }

        private static void ResetProgress(QuestSO quest, QuestProgress progress)
        {
            if (progress.State == QuestState.Completed)
            {
                progress.Objectives = quest.Objectives.Select(_ => new ObjectiveProgress { IsDone = true }).ToList();
                return;
            }

            if (progress.State != QuestState.Locked) progress.State = QuestState.Available;
            progress.Elapsed = 0f;
            progress.UsedKeys.Clear();
            progress.Objectives = quest.Objectives.Select(_ => new ObjectiveProgress()).ToList();
        }

        private void Fail(QuestSO quest)
        {
            ResetProgress(quest, GetProgress(quest));
            Failed?.Invoke(quest);
            Changed?.Invoke();
        }

        private void Complete(QuestSO quest)
        {
            QuestProgress progress = GetProgress(quest);
            progress.State = QuestState.Completed;

            QuestReward reward = CollectReward(quest, progress);
            GrantReward(reward);
            foreach (string flag in quest.GrantedFlags) GrantFlag(flag);

            Completed?.Invoke(quest, reward);
            Changed?.Invoke();
            Refresh();
        }

        private static QuestReward CollectReward(QuestSO quest, QuestProgress progress)
        {
            var total = new QuestReward();
            AddTo(total, quest.Reward);
            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                if (quest.Objectives[i].Optional && progress.Objectives[i].IsDone) AddTo(total, quest.Objectives[i].Reward);
            }
            return total;
        }

        private static void AddTo(QuestReward total, QuestReward added)
        {
            total.Exp += added.Exp;
            total.Gold += added.Gold;
            foreach (ItemAmount item in added.Items) AddItem(total.Items, item);
        }

        private static void AddItem(List<ItemAmount> items, ItemAmount added)
        {
            ItemAmount existing = items.Find(item => item.ItemId == added.ItemId);
            if (existing != null) existing.Amount += added.Amount;
            else items.Add(new ItemAmount { ItemId = added.ItemId, DisplayName = added.DisplayName, Amount = added.Amount });
        }

        private void GrantReward(QuestReward reward)
        {
            Data.Exp += reward.Exp;
            Data.Gold += reward.Gold;
            foreach (ItemAmount item in reward.Items) AddItem(Data.Items, item);
        }

        private void GrantFlag(string flag)
        {
            if (string.IsNullOrEmpty(flag) || Data.Flags.Contains(flag)) return;

            Data.Flags.Add(flag);
            FlagGranted?.Invoke(flag);
        }
        #endregion

        #region --- TIẾN ĐỘ ---
        public void Raise(in QuestSignal signal)
        {
            // Chụp danh sách trước: nhiệm vụ mở ra vì tín hiệu này không được tính luôn chính tín hiệu đó.
            List<QuestSO> running = RunningQuests.ToList();

            if (signal.Type == QuestSignalType.Reach) StartByLocation(signal.TargetId);

            foreach (QuestSO quest in running) Apply(quest, signal);
        }

        /// <summary>Bộ đếm giờ và mục tiêu trụ lại một khu vực.</summary>
        public void Tick(float deltaTime, IReadOnlyCollection<string> occupiedLocations)
        {
            foreach (QuestSO quest in RunningQuests.ToList())
            {
                QuestProgress progress = GetProgress(quest);
                progress.Elapsed += deltaTime;

                if (progress.State == QuestState.Active && quest.TimeLimit > 0f && progress.Elapsed >= quest.TimeLimit)
                {
                    Fail(quest);
                    continue;
                }

                bool hasFinished = false;
                foreach (var (objective, state) in GetCurrentObjectives(quest).ToList())
                {
                    if (objective.Type == ObjectiveType.WithinTime)
                    {
                        state.Elapsed += deltaTime;
                        if (state.Elapsed > objective.Required) state.IsBroken = true;
                    }
                    else if (objective.Type == ObjectiveType.Survive && occupiedLocations.Contains(objective.LocationId))
                    {
                        state.Elapsed += deltaTime;
                        state.Count = Math.Min(objective.Required, (int)state.Elapsed);
                        if (state.Count < objective.Required) continue;

                        FinishObjective(quest, objective, state);
                        hasFinished = true;
                    }
                }
                if (!hasFinished) continue;

                Changed?.Invoke();
                Advance(quest);
            }
        }

        private void StartByLocation(string locationId)
        {
            foreach (QuestSO quest in _quests)
            {
                if (quest.StartMode == QuestStartMode.Location && quest.StartLocationIds.Contains(locationId)) TryAccept(quest);
            }
        }

        private void Apply(QuestSO quest, in QuestSignal signal)
        {
            QuestProgress progress = GetProgress(quest);
            bool hasChanged = false;

            foreach (var (objective, state) in GetCurrentObjectives(quest).ToList())
            {
                if (IsBrokenBy(objective, signal))
                {
                    state.IsBroken = true;
                    hasChanged = true;
                    continue;
                }
                if (!Matches(objective, signal, progress)) continue;

                hasChanged = true;
                if (objective.Type == ObjectiveType.CollectDrop && !RollDrop(objective, state)) continue;
                if (objective.Type == ObjectiveType.Interact && !string.IsNullOrEmpty(signal.Key)) progress.UsedKeys.Add(signal.Key);

                state.Count++;
                if (state.Count >= objective.Required) FinishObjective(quest, objective, state);
            }
            if (!hasChanged) return;

            Changed?.Invoke();
            Advance(quest);
        }

        private static bool IsBrokenBy(QuestObjective objective, in QuestSignal signal) =>
            (objective.Type == ObjectiveType.NoDamage && signal.Type == QuestSignalType.DamageTaken)
            || (objective.Type == ObjectiveType.NoDeath && signal.Type == QuestSignalType.HeroDied);

        private static bool Matches(QuestObjective objective, in QuestSignal signal, QuestProgress progress)
        {
            if (!TryGetSignalType(objective.Type, out QuestSignalType expected) || expected != signal.Type) return false;
            if (!string.IsNullOrEmpty(objective.TargetId) && objective.TargetId != signal.TargetId) return false;

            switch (objective.Type)
            {
                case ObjectiveType.Interact:
                    return !progress.UsedKeys.Contains(signal.Key);

                case ObjectiveType.Kill:
                    return IsInLocation(objective, signal)
                           && (!objective.RequireOvercoming || signal.IsOvercoming)
                           && (!objective.RequireUltimate || signal.ByUltimate)
                           && HasRequiredElement(objective, signal);

                case ObjectiveType.CollectDrop:
                case ObjectiveType.OvercomeHit:
                    return IsInLocation(objective, signal);

                default:
                    return true;
            }
        }

        private static bool TryGetSignalType(ObjectiveType type, out QuestSignalType signal)
        {
            switch (type)
            {
                case ObjectiveType.Reach: signal = QuestSignalType.Reach; return true;
                case ObjectiveType.Talk: signal = QuestSignalType.Talk; return true;
                case ObjectiveType.Interact: signal = QuestSignalType.Interact; return true;
                case ObjectiveType.Kill:
                case ObjectiveType.CollectDrop: signal = QuestSignalType.Kill; return true;
                case ObjectiveType.UseUltimate: signal = QuestSignalType.UseUltimate; return true;
                case ObjectiveType.SwitchHero: signal = QuestSignalType.SwitchHero; return true;
                case ObjectiveType.TargetEnemy: signal = QuestSignalType.TargetEnemy; return true;
                case ObjectiveType.OvercomeHit: signal = QuestSignalType.OvercomeHit; return true;
                case ObjectiveType.PartySynergy: signal = QuestSignalType.PartySynergy; return true;
                default: signal = default; return false;
            }
        }

        private static bool IsInLocation(QuestObjective objective, in QuestSignal signal) =>
            string.IsNullOrEmpty(objective.LocationId) || signal.Locations.Contains(objective.LocationId);

        private static bool HasRequiredElement(QuestObjective objective, in QuestSignal signal)
        {
            if (objective.Elements.Count == 0 || objective.Elements.Contains(signal.Element)) return true;

            // Đội không có hệ yêu cầu thì đòn nào cũng tính, để nhiệm vụ không bị kẹt.
            return !objective.Elements.Any(signal.PartyElements.Contains);
        }

        private bool RollDrop(QuestObjective objective, ObjectiveProgress state)
        {
            bool isGuaranteed = objective.DropPity > 0 && state.DropMisses >= objective.DropPity;
            if (isGuaranteed || _random() < objective.DropChance)
            {
                state.DropMisses = 0;
                return true;
            }
            state.DropMisses++;
            return false;
        }

        private void FinishObjective(QuestSO quest, QuestObjective objective, ObjectiveProgress state)
        {
            state.Count = objective.Required;
            state.IsDone = true;
            GrantFlag(objective.GrantedFlag);
            ObjectiveCompleted?.Invoke(quest, objective);
        }

        /// <summary>Xong hết mục tiêu bắt buộc thì chờ trả, hoặc hoàn thành luôn nếu tự trả.</summary>
        private void Advance(QuestSO quest)
        {
            QuestProgress progress = GetProgress(quest);
            if (progress.State != QuestState.Active || GetCurrentStage(quest) != int.MaxValue) return;

            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                if (quest.Objectives[i].IsCondition && !progress.Objectives[i].IsBroken) progress.Objectives[i].IsDone = true;
            }

            if (string.IsNullOrEmpty(quest.TurnInNpcId))
            {
                Complete(quest);
                return;
            }

            progress.State = QuestState.ReadyToTurnIn;
            ReadyToTurnIn?.Invoke(quest);
            Changed?.Invoke();
        }
        #endregion
    }
}
