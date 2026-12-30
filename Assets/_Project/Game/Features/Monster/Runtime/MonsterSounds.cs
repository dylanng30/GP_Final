using System;
using UnityEngine;

namespace Game.Monster
{
    /// <summary>Key trong CombatSoundBank cho từng hành động của một loại quái. Để trống thì hành động đó im lặng.</summary>
    [Serializable]
    public sealed class MonsterSounds
    {
        [Tooltip("Phát hiện mục tiêu, boss dùng tiếng gầm")]
        public string AlertKey = "";
        [Tooltip("Số giây tối thiểu giữa hai lần kêu khi phát hiện mục tiêu")]
        public float AlertCooldown = 6f;
        public string AttackKey = "";
        public string HurtKey = "";
        [Tooltip("Để trống thì dùng tiếng chết chung trong CombatFeedbackConfig")]
        public string DeathKey = "";
        public string RespawnKey = "";
        public string StepKey = "";
        [Tooltip("Quãng đường của một bước chân (m)")]
        public float StepDistance = 2.4f;
    }
}
