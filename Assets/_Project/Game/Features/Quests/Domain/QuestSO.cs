using System.Collections.Generic;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Cấu hình một nhiệm vụ. Không lưu tiến độ ở đây, xem <see cref="QuestLog"/>.</summary>
    [CreateAssetMenu(fileName = "NewQuest", menuName = "RPG/Quests/Quest")]
    public class QuestSO : ScriptableObject
    {
        public string QuestId;
        public string Title;
        public string EnglishTitle;
        public QuestCategory Category;

        [Header("--- MỞ VÀ NHẬN ---")]
        [Tooltip("Id các nhiệm vụ phải xong trước")]
        public List<string> Prerequisites = new List<string>();
        public QuestStartMode StartMode;
        public string GiverNpcId;
        public List<string> StartLocationIds = new List<string>();
        [Tooltip("Dòng hiện trên HUD khi nhiệm vụ chính đã mở nhưng chưa nhận")]
        public string StartHint;

        [Header("--- MỤC TIÊU ---")]
        public List<QuestObjective> Objectives = new List<QuestObjective>();
        [Tooltip("Số giây tối đa, hết giờ thì thất bại và nhận lại được ngay. 0 = không giới hạn")]
        public float TimeLimit;

        [Header("--- TRẢ ---")]
        [Tooltip("Để trống thì tự trả ngay khi xong mục tiêu")]
        public string TurnInNpcId;
        public QuestReward Reward = new QuestReward();
        public List<string> GrantedFlags = new List<string>();

        [Header("--- CỔNG ---")]
        public List<string> GatesOpenedOnStart = new List<string>();
        public List<string> GatesOpenedOnComplete = new List<string>();

        [Header("--- THOẠI ---")]
        public List<DialogueLine> OfferDialogue = new List<DialogueLine>();
        public List<DialogueLine> ActiveDialogue = new List<DialogueLine>();
        public List<DialogueLine> TurnInDialogue = new List<DialogueLine>();
    }
}
