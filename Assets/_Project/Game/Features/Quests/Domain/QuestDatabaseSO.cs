using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Danh sách nhiệm vụ, NPC và nhân vật khách của một map.</summary>
    [CreateAssetMenu(fileName = "QuestDatabase", menuName = "RPG/Quests/Quest Database")]
    public class QuestDatabaseSO : ScriptableObject
    {
        [Tooltip("Thứ tự trong danh sách là thứ tự ưu tiên khi NPC có nhiều nhiệm vụ")]
        public List<QuestSO> Quests = new List<QuestSO>();
        public List<NpcDefinition> Npcs = new List<NpcDefinition>();
        public List<GuestDefinition> Guests = new List<GuestDefinition>();

        public NpcDefinition FindNpc(string npcId) => Npcs.Find(npc => npc.NpcId == npcId);

        public string GetNpcName(string npcId) => FindNpc(npcId)?.DisplayName ?? npcId;
    }

    [Serializable]
    public class NpcDefinition
    {
        public string NpcId;
        public string DisplayName;
        [TextArea] public string Greeting;
    }

    /// <summary>Hero vào đội khi cờ được bật.</summary>
    [Serializable]
    public class GuestDefinition
    {
        public string Flag;
        public string HeroId;
        public string DisplayName;
    }
}
