using Dylanng;
using Game.Events;
using Game.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Hud
{
    /// <summary>Nút Tương tác, hiện khi hero đứng gần NPC hoặc vật nhiệm vụ.</summary>
    public sealed class InteractPromptWidget : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text label;

        private void Awake()
        {
            button.onClick.AddListener(OnClicked);
            EventBus.Subscribe<InteractPromptChangedEvent>(OnPromptChanged);
            button.gameObject.SetActive(false);
        }

        private void OnDestroy() => EventBus.Unsubscribe<InteractPromptChangedEvent>(OnPromptChanged);

        private void OnPromptChanged(InteractPromptChangedEvent evt)
        {
            bool hasPrompt = !string.IsNullOrEmpty(evt.Prompt);
            button.gameObject.SetActive(hasPrompt);
            if (!hasPrompt) return;

            bool usesKeyboard = ServiceLocator.Get<InputManager>().UsePCInput;
            label.text = usesKeyboard ? $"[{QuestInteractor.InteractKey}]  {evt.Prompt}" : evt.Prompt;
        }

        private static void OnClicked()
        {
            if (QuestManager.Current != null) QuestManager.Current.GetComponent<QuestInteractor>().Interact();
        }
    }
}
