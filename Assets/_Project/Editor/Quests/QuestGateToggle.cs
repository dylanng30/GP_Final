using System.Linq;
using Game.Quests;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Quests
{
    /// <summary>
    /// Bật hoặc tắt việc chặn khu vực. Đổi ngoài Play Mode thì ghi vào scene (nhớ lưu scene),
    /// đổi trong Play Mode thì có tác dụng ngay và chỉ cho lần chơi đó.
    /// </summary>
    public static class QuestGateToggle
    {
        private const string MenuPath = "Tools/Elementia/Quests/Area Gates Enabled";

        [MenuItem(MenuPath, priority = 0)]
        private static void Toggle()
        {
            QuestManager manager = FindManager();
            var serialized = new SerializedObject(manager);
            SerializedProperty property = serialized.FindProperty("gatesEnabled");
            property.boolValue = !property.boolValue;
            serialized.ApplyModifiedProperties();
            Debug.Log($"[Quests] Chặn khu vực: {(property.boolValue ? "BẬT" : "TẮT")}", manager);
        }

        [MenuItem(MenuPath, true)]
        private static bool Validate()
        {
            QuestManager manager = FindManager();
            Menu.SetChecked(MenuPath, manager != null && manager.GatesEnabled);
            return manager != null;
        }

        private static QuestManager FindManager() => Object.FindObjectsByType<QuestManager>().FirstOrDefault();
    }
}
