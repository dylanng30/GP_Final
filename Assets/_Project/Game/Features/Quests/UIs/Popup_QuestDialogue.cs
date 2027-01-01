using Dylanng;
using Game.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Popups.Quests
{
    /// <summary>Hộp thoại NPC. Chạm bất kỳ đâu hoặc bấm F để đọc tiếp, câu cuối có thể hỏi nhận nhiệm vụ.</summary>
    public sealed class Popup_QuestDialogue : UIPopup
    {
        [SerializeField] private TMP_Text speakerText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private GameObject continueHint;
        [SerializeField] private Button advanceBtn;
        [SerializeField] private GameObject choicePanel;
        [SerializeField] private Button acceptBtn;
        [SerializeField] private Button declineBtn;

        private DialogueRequest _request;
        private int _lineIndex;
        private int _openedFrame;

        private bool IsLastLine => _lineIndex >= _request.Lines.Count - 1;
        private bool IsAsking => IsLastLine && _request.AsksToAccept;

        public override void Initialize()
        {
            base.Initialize();
            advanceBtn.onClick.AddListener(Advance);
            acceptBtn.onClick.AddListener(() => Finish(true));
            declineBtn.onClick.AddListener(() => Finish(false));
        }

        public override void Setup(object data = null)
        {
            _request = (DialogueRequest)data;
            _lineIndex = 0;
            _openedFrame = Time.frameCount;
            ShowLine();
        }

        private void Update()
        {
            // Phím F vừa mở hộp thoại không được tính là đọc tiếp.
            if (Time.frameCount == _openedFrame || !Input.GetKeyDown(QuestInteractor.InteractKey)) return;

            if (IsAsking) Finish(true);
            else Advance();
        }

        private void Advance()
        {
            if (IsAsking) return;

            if (IsLastLine)
            {
                Finish(true);
                return;
            }
            _lineIndex++;
            ShowLine();
        }

        private void ShowLine()
        {
            DialogueLine line = _request.Lines[_lineIndex];
            string speakerId = string.IsNullOrEmpty(line.SpeakerId) ? _request.DefaultSpeakerId : line.SpeakerId;

            QuestManager.Current.Dialogue.ShowSpeaker(speakerId);
            speakerText.text = QuestManager.Current.Database.GetNpcName(speakerId);
            bodyText.text = line.Text;
            choicePanel.SetActive(IsAsking);
            continueHint.SetActive(!IsAsking);
        }

        private void Finish(bool isConfirmed) => QuestManager.Current.Dialogue.Finish(_request, isConfirmed);
    }
}
