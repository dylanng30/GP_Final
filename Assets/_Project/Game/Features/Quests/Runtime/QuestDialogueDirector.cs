using System;
using System.Collections.Generic;
using Dylanng;
using Game.UIs.Popups.Quests;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Một đoạn hội thoại chờ hiện.</summary>
    public sealed class DialogueRequest
    {
        public string DefaultSpeakerId;
        public IReadOnlyList<DialogueLine> Lines;

        /// <summary>Có nút Nhận và Để sau ở câu cuối.</summary>
        public bool AsksToAccept;

        /// <summary>Chạy khi đọc hết, hoặc khi bấm Nhận nếu có hỏi.</summary>
        public Action Confirmed;
    }

    /// <summary>Chọn lời thoại khi nói chuyện với NPC và xếp hàng các đoạn hội thoại để không chồng lên nhau.</summary>
    public sealed class QuestDialogueDirector : IDisposable
    {
        private readonly QuestManager _quests;
        private readonly Queue<DialogueRequest> _queue = new Queue<DialogueRequest>();

        public bool IsOpen { get; private set; }

        /// <summary>Người đang nói câu hiện trên hộp thoại, null nếu không có thoại.</summary>
        public string SpeakerId { get; private set; }

        /// <summary>Frame vừa đóng thoại, để phím F đóng thoại không mở lại ngay.</summary>
        public int LastClosedFrame { get; private set; } = -1;

        public QuestDialogueDirector(QuestManager quests)
        {
            _quests = quests;
            quests.Log.Started += OnQuestStarted;
            quests.Log.ObjectiveCompleted += OnObjectiveCompleted;
            quests.Log.Completed += OnQuestCompleted;
        }

        public void Dispose()
        {
            _queue.Clear();
            if (IsOpen) Close();
        }

        /// <summary>Ưu tiên: trả nhiệm vụ, mục tiêu nói chuyện, nhiệm vụ mới, nhắc việc đang làm, câu chào.</summary>
        public void TalkTo(string npcId)
        {
            QuestLog log = _quests.Log;

            QuestSO quest = log.FindTurnInQuest(npcId);
            if (quest != null)
            {
                Play(npcId, quest.TurnInDialogue, () => log.TryTurnIn(quest));
                return;
            }

            quest = log.FindTalkQuest(npcId);
            if (quest != null)
            {
                Play(npcId, log.FindTalkObjective(quest, npcId).Dialogue, () => log.Raise(new QuestSignal(QuestSignalType.Talk, npcId)));
                return;
            }

            quest = log.FindOfferedQuest(npcId);
            if (quest != null)
            {
                Offer(npcId, quest);
                return;
            }

            foreach (QuestSO running in log.RunningQuests)
            {
                if (running.GiverNpcId != npcId || running.ActiveDialogue.Count == 0) continue;
                Play(npcId, running.ActiveDialogue, null);
                return;
            }

            Say(npcId, _quests.Database.FindNpc(npcId)?.Greeting);
        }

        private void Offer(string npcId, QuestSO quest)
        {
            if (!_quests.Log.CanAccept(quest))
            {
                Say(npcId, "Ngươi đang nhận nhiều việc quá rồi. Làm xong bớt rồi quay lại nhé.");
                return;
            }

            Enqueue(new DialogueRequest
            {
                DefaultSpeakerId = npcId,
                Lines = quest.OfferDialogue,
                AsksToAccept = true,
                Confirmed = () => _quests.Log.TryAccept(quest)
            });
        }

        private void Say(string npcId, string text) =>
            Play(npcId, new[] { new DialogueLine { Text = text ?? string.Empty } }, null);

        private void Play(string speakerId, IReadOnlyList<DialogueLine> lines, Action confirmed)
        {
            // Dữ liệu thiếu thoại thì vẫn phải cho nhiệm vụ đi tiếp.
            if (lines.Count == 0)
            {
                confirmed?.Invoke();
                return;
            }
            Enqueue(new DialogueRequest { DefaultSpeakerId = speakerId, Lines = lines, Confirmed = confirmed });
        }

        /// <summary>Nhiệm vụ nhận từ NPC đã đọc thoại lúc mời, nhiệm vụ tự kích hoạt thì đọc lúc bắt đầu.</summary>
        private void OnQuestStarted(QuestSO quest)
        {
            if (quest.StartMode != QuestStartMode.Npc) Play(quest.GiverNpcId, quest.OfferDialogue, null);
        }

        private void OnObjectiveCompleted(QuestSO quest, QuestObjective objective)
        {
            if (objective.Type != ObjectiveType.Talk) Play(quest.GiverNpcId, objective.Dialogue, null);
        }

        /// <summary>Nhiệm vụ tự trả không gặp NPC nên thoại kết đọc ngay khi xong.</summary>
        private void OnQuestCompleted(QuestSO quest, QuestReward reward)
        {
            if (string.IsNullOrEmpty(quest.TurnInNpcId)) Play(quest.GiverNpcId, quest.TurnInDialogue, null);
        }

        private void Enqueue(DialogueRequest request)
        {
            _queue.Enqueue(request);
            if (!IsOpen) ShowNext();
        }

        private void ShowNext()
        {
            DialogueRequest request = _queue.Dequeue();
            var popup = ServiceLocator.Get<UIManager>().OpenPopup<Popup_QuestDialogue>(request, isImmediate: true);
            if (popup == null)
            {
                request.Confirmed?.Invoke();
                return;
            }
            SetOpen(true);
        }

        /// <summary>Popup gọi mỗi khi hiện một câu, để nhân vật trong scene biết tới lượt mình.</summary>
        public void ShowSpeaker(string speakerId) => SpeakerId = speakerId;

        /// <summary>Popup gọi khi người chơi đọc xong hoặc chọn nút.</summary>
        public void Finish(DialogueRequest request, bool isConfirmed)
        {
            Close();
            if (isConfirmed) request.Confirmed?.Invoke();
            if (!IsOpen && _queue.Count > 0) ShowNext();
        }

        private void Close()
        {
            ServiceLocator.Get<UIManager>()?.CloseCurrentPopup();
            SetOpen(false);
            LastClosedFrame = Time.frameCount;
        }

        private void SetOpen(bool isOpen)
        {
            IsOpen = isOpen;
            if (!isOpen) SpeakerId = null;
            ServiceLocator.Get<InputManager>()?.SetGameplayLocked(isOpen);
        }
    }
}
