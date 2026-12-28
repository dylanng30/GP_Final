using System;
using System.Collections.Generic;
using Game.Data.Hero;

namespace Game.Quests
{
    /// <summary>Một việc vừa xảy ra trong game mà nhiệm vụ có thể quan tâm.</summary>
    public struct QuestSignal
    {
        public QuestSignalType Type;
        public string TargetId;

        /// <summary>Id riêng của vật tương tác, để một vật không được tính hai lần.</summary>
        public string Key;

        /// <summary>Các địa điểm chứa nơi xảy ra.</summary>
        public IReadOnlyCollection<string> Locations;

        public GameElement Element;
        public IReadOnlyCollection<GameElement> PartyElements;
        public bool IsOvercoming;
        public bool ByUltimate;

        public QuestSignal(QuestSignalType type, string targetId = null)
        {
            this = default;
            Type = type;
            TargetId = targetId;
            Locations = Array.Empty<string>();
            PartyElements = Array.Empty<GameElement>();
        }
    }
}
