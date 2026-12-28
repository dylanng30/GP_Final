using System.Linq;
using Dylanng;
using Game.Events;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using Game.World;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Cho nhân vật khách (Elderthorn, Kael) vào đội khi cờ của họ bật. Đội đã đủ người thì không thay ai.</summary>
    public sealed class QuestGuestJoiner
    {
        private const float FormationSpacing = 2f;
        private const float ActorRadius = 0.6f;
        private const float ActorHeight = 2.6f;

        private readonly QuestManager _quests;

        public QuestGuestJoiner(QuestManager quests)
        {
            _quests = quests;
            quests.Log.FlagGranted += OnFlagGranted;

            // Đội hình không nằm trong save nhiệm vụ nên khách đã gia nhập phải vào lại mỗi lần tải map.
            foreach (GuestDefinition guest in quests.Database.Guests)
            {
                if (quests.Log.HasFlag(guest.Flag)) TryJoin(guest);
            }
        }

        private void OnFlagGranted(string flag)
        {
            GuestDefinition guest = _quests.Database.Guests.Find(entry => entry.Flag == flag);
            if (guest != null && TryJoin(guest)) EventBus.Publish(new QuestToastEvent(guest.DisplayName, "đã gia nhập đội"));
        }

        private bool TryJoin(GuestDefinition guest)
        {
            var roster = ServiceLocator.Get<PartyManager>();
            if (roster == null || roster.HeroIds.Contains(guest.HeroId)) return false;

            HeroInstance leader = _quests.Party.GetActiveHero();
            Vector3 position = leader != null ? leader.transform.position : Vector3.zero;
            Quaternion rotation = leader != null ? leader.transform.rotation : Quaternion.identity;
            if (!roster.TryAddHero(guest.HeroId)) return false;
            if (leader == null) return true;

            // Đổi sĩ số làm PartyCombatManager dựng lại cả đội ở điểm xuất phát, nên đưa đội về chỗ đang đứng.
            var heroes = _quests.Party.ActiveHeroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                Vector3 spot = PlayerSpawnPoint.GetFormationPosition(position, rotation, i, heroes.Count,
                    FormationSpacing, ActorRadius, ActorHeight);
                WorldRespawnService.Teleport(heroes[i], spot, rotation);
            }
            return true;
        }
    }
}
