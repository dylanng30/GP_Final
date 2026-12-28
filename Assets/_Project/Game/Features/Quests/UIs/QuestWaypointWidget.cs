using Game.Gameplay.Entities;
using Game.Quests;
using TMPro;
using UnityEngine;

namespace Game.UIs.Hud
{
    /// <summary>Dấu chỉ đường trên màn hình tới mục tiêu nhiệm vụ đang theo dõi, kèm khoảng cách. Ngoài khung hình thì bám vào mép.</summary>
    public sealed class QuestWaypointWidget : MonoBehaviour
    {
        private const float HeadHeight = 2.8f;
        private const float HideDistance = 4f;

        [SerializeField] private RectTransform marker;
        [SerializeField] private TMP_Text distanceText;
        [Tooltip("Khoảng cách tối thiểu tới mép màn hình, theo tỉ lệ chiều cao")]
        [SerializeField] private float edgeMargin = 0.12f;

        private void LateUpdate()
        {
            QuestNavigator navigator = QuestManager.Current != null ? QuestManager.Current.Navigator : null;
            HeroInstance hero = navigator != null ? QuestManager.Current.Party.GetActiveHero() : null;
            Camera view = Camera.main;

            bool isVisible = false;
            if (hero != null && view != null && navigator.TryGetTarget(out QuestTarget target))
            {
                float distance = Vector3.Distance(hero.transform.position, target.Position);
                isVisible = distance > HideDistance;
                if (isVisible)
                {
                    marker.position = ToScreen(view, target.Position + Vector3.up * HeadHeight);
                    distanceText.SetText("{0:0} m", distance);
                }
            }
            if (marker.gameObject.activeSelf != isVisible) marker.gameObject.SetActive(isVisible);
        }

        private Vector3 ToScreen(Camera view, Vector3 target)
        {
            Vector3 point = view.WorldToScreenPoint(target);
            // Mục tiêu sau lưng bị lật qua tâm màn hình.
            if (point.z < 0f)
            {
                point.x = Screen.width - point.x;
                point.y = 0f;
            }

            float margin = Screen.height * edgeMargin;
            return new Vector3(
                Mathf.Clamp(point.x, margin, Screen.width - margin),
                Mathf.Clamp(point.y, margin, Screen.height - margin), 0f);
        }
    }
}
