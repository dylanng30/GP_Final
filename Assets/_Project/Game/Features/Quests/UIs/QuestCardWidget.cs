using System.Text;
using Game.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Hud
{
    /// <summary>Một thẻ nhiệm vụ trên HUD: loại, tên, các mục tiêu đang làm và thời gian còn lại.</summary>
    public sealed class QuestCardWidget : MonoBehaviour
    {
        private const int MaxObjectiveLines = 3;

        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text description;
        [Tooltip("Dòng nhắc bấm để tự chạy")]
        [SerializeField] private TMP_Text hint;
        [SerializeField] private Button button;

        private readonly StringBuilder _text = new StringBuilder();
        private QuestSO _quest;

        private void Awake() => button.onClick.AddListener(OnClicked);

        private void OnClicked() => QuestManager.Current.Navigator.Toggle(_quest);

        public void Hide() => gameObject.SetActive(false);

        public void Show(QuestManager quests, QuestSO quest)
        {
            _quest = quest;
            gameObject.SetActive(true);
            title.text = (quest.Category == QuestCategory.Main ? "[ Chính ]  " : "[ Phụ ]  ") + quest.Title;
            description.text = Describe(quests, quest);

            bool isRunning = quests.Navigator.IsRunning && quests.Navigator.Tracked == quest;
            hint.text = isRunning ? "Đang tự chạy, chạm để dừng" : "Chạm để tự chạy tới";
        }

        private string Describe(QuestManager quests, QuestSO quest)
        {
            switch (quests.Log.GetState(quest))
            {
                case QuestState.Available:
                    return quest.StartHint;
                case QuestState.ReadyToTurnIn:
                    return "Quay lại gặp " + quests.Database.GetNpcName(quest.TurnInNpcId);
            }

            _text.Clear();
            int lines = 0;
            // Mục tiêu bắt buộc trước, tùy chọn chỉ hiện nếu còn chỗ.
            foreach (bool isOptional in new[] { false, true })
            {
                foreach (var (objective, progress) in quests.Log.GetCurrentObjectives(quest))
                {
                    if (objective.Optional != isOptional || lines >= MaxObjectiveLines) continue;
                    if (lines++ > 0) _text.Append('\n');
                    _text.Append(QuestText.Describe(objective, progress));
                }
            }

            float remaining = quests.Log.GetRemainingTime(quest);
            if (remaining > 0f)
            {
                int seconds = Mathf.CeilToInt(remaining);
                _text.Append($"\nCòn {seconds / 60}:{seconds % 60:00}");
            }
            return _text.ToString();
        }
    }
}
