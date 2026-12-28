using System.Collections.Generic;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Thứ hero đứng gần có thể bấm nút Tương tác.</summary>
    public interface IQuestInteractable
    {
        Vector3 Position { get; }
        float Radius { get; }
        string Prompt { get; }
        bool CanInteract { get; }
        /// <summary>Tự kích hoạt khi hero chạm vào, không cần bấm nút.</summary>
        bool TriggersOnTouch { get; }
        void Interact();
    }

    /// <summary>Các đối tượng nhiệm vụ đang bật trong scene. Mỗi đối tượng tự thêm và gỡ mình theo OnEnable, OnDisable.</summary>
    public static class QuestWorld
    {
        public static readonly List<IQuestInteractable> Interactables = new List<IQuestInteractable>();
        public static readonly List<QuestNpc> Npcs = new List<QuestNpc>();
        public static readonly List<QuestInteractable> Objects = new List<QuestInteractable>();
        public static readonly List<QuestLocation> Locations = new List<QuestLocation>();
        public static readonly List<QuestGate> Gates = new List<QuestGate>();
    }
}
