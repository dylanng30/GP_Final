namespace Game.Audio
{
    /// <summary>Key trong CombatSoundBank được gọi trực tiếp từ code. Key của skill, trạng thái, quái nằm trong asset.</summary>
    public static class SoundKeys
    {
        public const string HeroSwap = "hero_swap";
        public const string LockOn = "lock_on";
        public const string UltimateReady = "ultimate_ready";
        public const string SkillReady = "skill_ready";
        public const string Jump = "jump";
        public const string HeroRevive = "hero_revive";

        public const string StepGrass = "step_grass";
        public const string StepStone = "step_stone";
        public const string StepWood = "step_wood";

        public const string UiClick = "ui_click";
        public const string UiOpen = "ui_open";
        public const string UiClose = "ui_close";
        public const string UiConfirm = "ui_confirm";
        public const string UiError = "ui_error";

        public const string GachaRoll = "gacha_roll";
        public const string GachaNormal = "gacha_normal";
        public const string GachaRare = "gacha_rare";

        public const string Checkpoint = "checkpoint";
        public const string Portal = "portal";
    }
}
