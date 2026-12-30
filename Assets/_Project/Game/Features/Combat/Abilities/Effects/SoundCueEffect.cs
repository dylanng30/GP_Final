using System;
using Dylanng;
using Game.Combat.Abilities.Events;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>Phát một âm trong CombatSoundBank, dùng khi âm phải rơi đúng một thời điểm giữa skill hoặc kéo dài theo vùng.</summary>
    [Serializable]
    public class SoundCueEffect : IAbilityEffect
    {
        public string SoundKey = "";
        public EffectOrigin Origin = EffectOrigin.Point;
        [Tooltip("Lớn hơn 0 thì phát lặp trong chừng này giây rồi tắt dần, ví dụ tiếng mưa của vùng mưa")]
        public float LoopDuration = 0f;

        public void Execute(in AbilityContext context)
        {
            if (string.IsNullOrEmpty(SoundKey) || context.Caster == null) return;

            EventBus.Publish(new PlayAudioEvent(SoundKey, ResolvePosition(context), LoopDuration));
        }

        private Vector3 ResolvePosition(in AbilityContext context)
        {
            switch (Origin)
            {
                case EffectOrigin.Caster: return context.Caster.transform.position;
                case EffectOrigin.Target when context.Target != null: return context.Target.transform.position;
                default: return context.Point;
            }
        }
    }
}
