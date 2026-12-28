using System.Collections.Generic;

namespace Game.Quests
{
    /// <summary>Các câu chữ dùng chung của HUD nhiệm vụ.</summary>
    public static class QuestText
    {
        public static string Describe(QuestReward reward)
        {
            var parts = new List<string>();
            if (reward.Exp > 0) parts.Add(reward.Exp + " EXP");
            if (reward.Gold > 0) parts.Add(reward.Gold + " Vàng");
            foreach (ItemAmount item in reward.Items) parts.Add(item.Amount > 1 ? $"{item.Amount} {item.DisplayName}" : item.DisplayName);
            return string.Join("  •  ", parts);
        }

        public static string Describe(QuestObjective objective, ObjectiveProgress progress)
        {
            string text = objective.Optional ? "(Tùy chọn) " + objective.Description : objective.Description;
            if (objective.IsCondition || objective.Required <= 1) return text;

            string unit = objective.Type == ObjectiveType.Survive ? " giây" : string.Empty;
            return $"{text} ({progress.Count}/{objective.Required}{unit})";
        }
    }
}
