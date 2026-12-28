using System;
using System.Collections.Generic;
using Game.Data.Hero;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Một mục tiêu trong nhiệm vụ. Chỉ chứa cấu hình, tiến độ nằm ở <see cref="ObjectiveProgress"/>.</summary>
    [Serializable]
    public class QuestObjective
    {
        public string Description;
        public ObjectiveType Type;

        [Tooltip("Id của địa điểm, NPC, vật tương tác hoặc quái, tùy loại mục tiêu. Để trống với Kill nghĩa là quái nào cũng được")]
        public string TargetId;

        [Tooltip("Chỉ tính khi xảy ra trong địa điểm này. Cũng là nơi đặt dấu chỉ đường")]
        public string LocationId;

        [Min(1)] public int Required = 1;

        [Tooltip("Các mục tiêu cùng Stage làm song song, xong hết mới sang Stage kế")]
        public int Stage;
        public bool Optional;

        [Header("Kill")]
        [Tooltip("Hệ của đòn kết liễu. Bỏ qua nếu đội không có hero nào thuộc các hệ này")]
        public List<GameElement> Elements = new List<GameElement>();
        public bool RequireOvercoming;
        public bool RequireUltimate;

        [Header("CollectDrop")]
        [Range(0f, 1f)] public float DropChance = 1f;
        [Tooltip("Chắc chắn rơi sau số lần hụt liên tiếp này. 0 = không bảo hiểm")]
        public int DropPity;

        [Header("Khi xong")]
        [Tooltip("Cờ bật ngay khi xong mục tiêu, ví dụ guest_elderthorn")]
        public string GrantedFlag;
        public List<DialogueLine> Dialogue = new List<DialogueLine>();
        [Tooltip("Thưởng thêm của mục tiêu tùy chọn")]
        public QuestReward Reward = new QuestReward();

        public bool IsCondition => Type == ObjectiveType.WithinTime || Type == ObjectiveType.NoDamage || Type == ObjectiveType.NoDeath;
    }

    [Serializable]
    public class DialogueLine
    {
        [Tooltip("Id người nói. Để trống là NPC đang nói chuyện")]
        public string SpeakerId;
        [TextArea] public string Text;
    }

    [Serializable]
    public class QuestReward
    {
        public int Exp;
        public int Gold;
        public List<ItemAmount> Items = new List<ItemAmount>();
    }

    [Serializable]
    public class ItemAmount
    {
        public string ItemId;
        public string DisplayName;
        public int Amount = 1;
    }
}
