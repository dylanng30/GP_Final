using UnityEngine;

namespace Game.Quests
{
    /// <summary>
    /// NPC trong scene. Nhiệm vụ giao và nhận tra theo npcId trong QuestDatabase nên không khai báo lại ở đây.
    /// Thay model: xóa object con "Model" rồi đặt model mới vào, giữ nguyên IconAnchor và NameLabel.
    /// </summary>
    public sealed class QuestNpc : MonoBehaviour, IQuestInteractable
    {
        [SerializeField] private string npcId;
        [SerializeField] private float interactRadius = 2.5f;

        [Tooltip("Chỉ hiện khi có mục tiêu nói chuyện với NPC này, dùng cho nhân vật xuất hiện theo cốt truyện")]
        [SerializeField] private bool visibleOnlyWhenTargeted;
        [SerializeField] private GameObject content;
        [SerializeField] private NpcMarkerView markerView;

        public string NpcId => npcId;
        public Vector3 Position => transform.position;
        public float Radius => interactRadius;
        public bool TriggersOnTouch => false;
        public bool CanInteract => content.activeSelf;
        public string Prompt => "Nói chuyện với " + QuestManager.Current.Database.GetNpcName(npcId);

        private void OnEnable()
        {
            QuestWorld.Npcs.Add(this);
            QuestWorld.Interactables.Add(this);
        }

        private void OnDisable()
        {
            QuestWorld.Npcs.Remove(this);
            QuestWorld.Interactables.Remove(this);
        }

        public void Refresh(QuestLog log)
        {
            NpcMarker marker = log.GetNpcMarker(npcId, out QuestSO quest);
            if (visibleOnlyWhenTargeted) content.SetActive(marker != NpcMarker.None);
            markerView.Show(marker, quest != null && quest.Category == QuestCategory.Main);
        }

        public void Interact() => QuestManager.Current.Dialogue.TalkTo(npcId);

        private void OnDrawGizmosSelected() => QuestArea.Circle(transform.position, interactRadius).DrawGizmo(Color.green);
    }
}
