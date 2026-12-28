using System.Collections.Generic;
using Dylanng;
using Game.Events;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using Game.World;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>
    /// Cổng khu vực. Khi còn đóng: tường chắn lối chính, và hero đi vòng vào vùng cấm bị đưa về chỗ đứng hợp lệ gần nhất.
    /// Địa hình hở nên chỉ có tường thì người chơi đi vòng qua được.
    /// </summary>
    public sealed class QuestGate : MonoBehaviour
    {
        private const float ToastInterval = 3f;

        [SerializeField] private string gateId;
        [SerializeField] private GameObject barrier;
        [SerializeField] private QuestArea[] lockedAreas;
        [Tooltip("Nơi đưa hero về nếu chưa từng thấy hero đứng ngoài vùng cấm")]
        [SerializeField] private Vector3 returnPoint;

        private readonly Dictionary<HeroInstance, Vector3> _lastAllowed = new Dictionary<HeroInstance, Vector3>();
        private float _nextToastTime;

        private void OnEnable() => QuestWorld.Gates.Add(this);

        private void OnDisable() => QuestWorld.Gates.Remove(this);

        /// <summary>Điểm nằm trong vùng còn bị cổng này chặn.</summary>
        public bool Blocks(Vector3 position) => !IsOpen(QuestManager.Current) && IsLocked(position);

        private bool IsOpen(QuestManager quests) => !quests.GatesEnabled || quests.Log.IsGateOpen(gateId);

        private void Update()
        {
            QuestManager quests = QuestManager.Current;
            if (quests == null || quests.Log == null) return;

            bool isOpen = IsOpen(quests);
            if (barrier.activeSelf == isOpen) barrier.SetActive(!isOpen);
            if (isOpen) return;

            HeroInstance leader = quests.Party.GetActiveHero();
            foreach (HeroInstance hero in quests.Party.ActiveHeroes)
            {
                if (hero != null && !hero.IsDead) Restrict(hero, hero == leader);
            }
        }

        private void Restrict(HeroInstance hero, bool isLeader)
        {
            Vector3 position = hero.transform.position;
            if (!IsLocked(position))
            {
                if (hero.IsGrounded) _lastAllowed[hero] = position;
                return;
            }

            Vector3 target = _lastAllowed.TryGetValue(hero, out Vector3 allowed) ? allowed : returnPoint;
            WorldRespawnService.Teleport(hero, target, hero.transform.rotation);
            if (!isLeader || Time.time < _nextToastTime) return;

            _nextToastTime = Time.time + ToastInterval;
            Announce();
        }

        public void Announce()
        {
            QuestSO quest = QuestManager.Current.Log.FindGateQuest(gateId);
            EventBus.Publish(new QuestToastEvent("Khu vực chưa mở", quest != null ? "Cần nhiệm vụ: " + quest.Title : string.Empty));
        }

        private bool IsLocked(Vector3 position)
        {
            foreach (QuestArea area in lockedAreas)
            {
                if (area.Contains(position)) return true;
            }
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            if (lockedAreas == null) return;
            foreach (QuestArea area in lockedAreas) area.DrawGizmo(Color.magenta);
        }
    }
}
