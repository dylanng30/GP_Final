using System;
using System.Collections.Generic;
using Game.Combat.Feedback;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>Phủ ánh sáng lên lưỡi vũ khí của người thi triển trong một lúc, ví dụ kiếm tích điện.</summary>
    [Serializable]
    public class WeaponGlowEffect : IAbilityEffect
    {
        [Tooltip("Renderer có tên chứa chuỗi này được coi là vũ khí")]
        public string NameContains = "Sword";
        public Material GlowMaterial;
        public float Duration = 1f;

        public void Execute(in AbilityContext context)
        {
            if (context.Caster == null || GlowMaterial == null) return;

            var blades = new List<Renderer>();
            foreach (MeshRenderer candidate in context.Caster.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (candidate.name.IndexOf(NameContains, StringComparison.OrdinalIgnoreCase) >= 0) blades.Add(candidate);
            }
            if (blades.Count == 0) return;

            if (!context.Caster.TryGetComponent(out WeaponGlow glow)) glow = context.Caster.AddComponent<WeaponGlow>();
            glow.Play(blades, GlowMaterial, Duration);
        }
    }
}
