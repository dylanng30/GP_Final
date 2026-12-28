using System;
using System.Collections.Generic;

namespace Game.Quests
{
    [Serializable]
    public class QuestSaveData
    {
        public List<QuestProgress> Quests = new List<QuestProgress>();
        public List<string> Flags = new List<string>();

        // Game chưa có ví và túi đồ nên phần thưởng được cộng dồn ở đây.
        public int Exp;
        public int Gold;
        public List<ItemAmount> Items = new List<ItemAmount>();
    }

    [Serializable]
    public class QuestProgress
    {
        public string QuestId;
        public QuestState State;
        public float Elapsed;
        public List<ObjectiveProgress> Objectives = new List<ObjectiveProgress>();
        public List<string> UsedKeys = new List<string>();
    }

    [Serializable]
    public class ObjectiveProgress
    {
        public int Count;
        public bool IsDone;

        /// <summary>Điều kiện tùy chọn đã bị phá, không đạt được nữa trong lần nhận này.</summary>
        public bool IsBroken;
        public float Elapsed;
        public int DropMisses;
    }
}
