using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Vật nhiệm vụ: nhặt, thắp, chạm. Chỉ hiện khi có mục tiêu Interact đang cần targetId và vật chưa dùng.</summary>
    public sealed class QuestInteractable : MonoBehaviour, IQuestInteractable
    {
        [Tooltip("Id chung mà mục tiêu nhắc tới, ví dụ QI_MOONLEAF")]
        [SerializeField] private string targetId;
        [Tooltip("Id riêng của vật này, không trùng với vật khác")]
        [SerializeField] private string key;
        [SerializeField] private string prompt = "Nhặt";
        [SerializeField] private float interactRadius = 2.5f;
        [SerializeField] private bool triggersOnTouch;
        [Tooltip("Hồi đầy máu cả đội khi dùng, ví dụ đèn lồng của đền")]
        [SerializeField] private bool healsParty;

        [SerializeField] private GameObject readyVisual;
        [Tooltip("Hiện sau khi đã dùng, ví dụ ngọn lửa của đèn lồng. Có thể để trống")]
        [SerializeField] private GameObject usedVisual;

        private bool _isNeeded;

        public string TargetId => targetId;
        public Vector3 Position => transform.position;
        public float Radius => interactRadius;
        public string Prompt => prompt;
        public bool CanInteract => _isNeeded;
        public bool TriggersOnTouch => triggersOnTouch;

        private void OnEnable()
        {
            QuestWorld.Objects.Add(this);
            QuestWorld.Interactables.Add(this);
        }

        private void OnDisable()
        {
            QuestWorld.Objects.Remove(this);
            QuestWorld.Interactables.Remove(this);
        }

        public void Refresh(QuestLog log)
        {
            _isNeeded = log.IsInteractableNeeded(targetId, key);
            readyVisual.SetActive(_isNeeded);
            if (usedVisual != null) usedVisual.SetActive(log.IsInteractableUsed(key));
        }

        public void Interact()
        {
            if (healsParty) HealParty();
            QuestManager.Current.Log.Raise(new QuestSignal(QuestSignalType.Interact, targetId) { Key = key });
        }

        private static void HealParty()
        {
            foreach (HeroInstance hero in QuestManager.Current.Party.ActiveHeroes)
            {
                if (hero != null && !hero.IsDead) hero.Health.Restore(hero.Health.Max);
            }
        }
    }
}
