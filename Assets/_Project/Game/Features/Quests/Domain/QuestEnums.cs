namespace Game.Quests
{
    public enum QuestCategory { Main, Side }

    /// <summary>Thất bại không phải là một trạng thái riêng: nhiệm vụ quay về Available để nhận lại được ngay.</summary>
    public enum QuestState { Locked, Available, Active, ReadyToTurnIn, Completed }

    public enum QuestStartMode
    {
        /// <summary>Tự nhận ngay khi đủ điều kiện mở.</summary>
        Auto,
        /// <summary>Tự nhận khi hero bước vào một trong các StartLocationIds.</summary>
        Location,
        /// <summary>Nhận qua hội thoại với GiverNpcId.</summary>
        Npc
    }

    public enum ObjectiveType
    {
        Reach,
        Talk,
        Interact,
        Kill,
        /// <summary>Vật phẩm rơi từ quái TargetId theo DropChance.</summary>
        CollectDrop,
        /// <summary>Đứng trong LocationId đủ Required giây.</summary>
        Survive,
        UseUltimate,
        /// <summary>Đổi hero khi đang giao tranh.</summary>
        SwitchHero,
        TargetEnemy,
        /// <summary>Đánh trúng bằng đòn khắc hệ. Thay cho Element Break tới khi combat có cơ chế này.</summary>
        OvercomeHit,
        PartySynergy,

        // Điều kiện: đạt nếu chưa bị phá khi các mục tiêu bắt buộc xong.
        WithinTime,
        NoDamage,
        NoDeath
    }

    public enum QuestSignalType
    {
        Reach, Talk, Interact, Kill, UseUltimate, SwitchHero, TargetEnemy, OvercomeHit, PartySynergy, DamageTaken, HeroDied
    }

    /// <summary>Biểu tượng trên đầu NPC, giá trị lớn được ưu tiên hiện.</summary>
    public enum NpcMarker { None, Offer, Talk, TurnIn }
}
