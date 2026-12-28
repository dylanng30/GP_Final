using UnityEngine;

namespace Game.Quests
{
    /// <summary>Địa điểm có id. QuestManager kiểm tra hero đang điều khiển có đứng trong vùng hay không.</summary>
    public sealed class QuestLocation : MonoBehaviour
    {
        [SerializeField] private string locationId;
        [SerializeField] private float radius = 12f;

        public string LocationId => locationId;

        public bool Contains(Vector3 point) => QuestArea.Circle(transform.position, radius).Contains(point);

        private void OnEnable() => QuestWorld.Locations.Add(this);

        private void OnDisable() => QuestWorld.Locations.Remove(this);

        private void OnDrawGizmosSelected() => QuestArea.Circle(transform.position, radius).DrawGizmo(Color.yellow);
    }
}
