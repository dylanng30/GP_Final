using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Events;
using Game.Quests;
using UnityEngine;

namespace Game.UIs.Hud
{
    /// <summary>Các thẻ nhiệm vụ dưới la bàn. Thẻ đầu dành cho nhiệm vụ chính, còn lại là nhiệm vụ phụ mới nhận nhất.</summary>
    public sealed class QuestTrackerWidget : MonoBehaviour
    {
        // Đồng hồ và số giây trụ lại đổi liên tục mà không phát event.
        private const float RefreshInterval = 0.25f;

        [SerializeField] private QuestCardWidget[] cards;

        private readonly List<QuestSO> _shown = new List<QuestSO>();
        private float _timer;

        private void OnEnable()
        {
            EventBus.Subscribe<QuestLogChangedEvent>(OnQuestLogChanged);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<QuestLogChangedEvent>(OnQuestLogChanged);
        }

        private void OnQuestLogChanged(QuestLogChangedEvent evt) => Refresh();

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer <= 0f) Refresh();
        }

        private void Refresh()
        {
            _timer = RefreshInterval;
            QuestManager quests = QuestManager.Current;

            _shown.Clear();
            if (quests != null && quests.Log != null) CollectQuests(quests.Log);

            for (int i = 0; i < cards.Length; i++)
            {
                if (i < _shown.Count) cards[i].Show(quests, _shown[i]);
                else cards[i].Hide();
            }
        }

        private void CollectQuests(QuestLog log)
        {
            QuestSO main = log.CurrentMainQuest;
            if (main != null) _shown.Add(main);

            _shown.AddRange(log.RunningQuests.Where(quest => quest.Category == QuestCategory.Side)
                .OrderBy(quest => log.GetProgress(quest).Elapsed)
                .Take(cards.Length - _shown.Count));
        }
    }
}
