using Dylanng;
using Game.Events;
using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Tìm NPC hoặc vật nhiệm vụ gần hero nhất, báo cho HUD hiện nút và nhận phím F.</summary>
    public sealed class QuestInteractor : MonoBehaviour
    {
        public const KeyCode InteractKey = KeyCode.F;

        private IQuestInteractable _current;
        private string _prompt;

        private void OnDisable() => SetPrompt(null);

        private void Update()
        {
            QuestManager quests = QuestManager.Current;
            _current = quests.Dialogue.IsOpen ? null : FindNearest(quests.Party.GetActiveHero());
            SetPrompt(_current?.Prompt);
            if (_current == null) return;

            bool isPressed = quests.Dialogue.LastClosedFrame != Time.frameCount
                             && ServiceLocator.Get<InputManager>().UsePCInput && Input.GetKeyDown(InteractKey);
            if (_current.TriggersOnTouch || isPressed) Interact();
        }

        /// <summary>Gọi từ phím F và nút Tương tác trên HUD.</summary>
        public void Interact()
        {
            if (_current != null && _current.CanInteract) _current.Interact();
        }

        private static IQuestInteractable FindNearest(HeroInstance hero)
        {
            if (hero == null || hero.IsDead) return null;

            IQuestInteractable nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (IQuestInteractable candidate in QuestWorld.Interactables)
            {
                float distance = Vector3.Distance(hero.transform.position, candidate.Position);
                if (distance > candidate.Radius || distance >= nearestDistance || !candidate.CanInteract) continue;

                nearest = candidate;
                nearestDistance = distance;
            }
            return nearest;
        }

        private void SetPrompt(string prompt)
        {
            if (_prompt == prompt) return;

            _prompt = prompt;
            EventBus.Publish(new InteractPromptChangedEvent(prompt));
        }
    }
}
