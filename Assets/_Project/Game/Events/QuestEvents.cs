using Dylanng;
using Game.Quests;

namespace Game.Events
{
    /// <summary>Tiến độ, trạng thái hoặc danh sách nhiệm vụ đổi. HUD vẽ lại từ QuestManager.Current.</summary>
    public struct QuestLogChangedEvent : IEvent
    {
    }

    /// <summary>Thông báo ngắn giữa màn hình: nhận, xong, thất bại nhiệm vụ, khu vực bị chặn.</summary>
    public struct QuestToastEvent : IEvent
    {
        public string Header;
        public string Body;

        public QuestToastEvent(string header, string body)
        {
            Header = header;
            Body = body;
        }
    }

    /// <summary>Vật hoặc NPC gần nhất có thể tương tác vừa đổi. Prompt rỗng là không có gì.</summary>
    public struct InteractPromptChangedEvent : IEvent
    {
        public string Prompt;

        public InteractPromptChangedEvent(string prompt)
        {
            Prompt = prompt;
        }
    }
}
