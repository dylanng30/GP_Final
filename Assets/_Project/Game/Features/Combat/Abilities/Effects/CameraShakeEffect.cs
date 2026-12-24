using System;
using Dylanng;
using Game.Gameplay.Controllers;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Rung camera khi đòn nặng rơi gần hero đang điều khiển, càng xa càng nhẹ.
    /// Dùng cho skill của quái: người chơi thấy rung dù không phải người ra đòn.
    /// </summary>
    [Serializable]
    public class CameraShakeEffect : IAbilityEffect
    {
        public float Strength = 0.3f;
        [Tooltip("Ngoài khoảng cách này thì không rung")]
        public float Radius = 14f;

        public void Execute(in AbilityContext context)
        {
            if (Strength <= 0f || Radius <= 0f || CameraController.Instance == null) return;

            HeroInstance active = ServiceLocator.Get<PartyCombatManager>()?.GetActiveHero();
            if (active == null) return;

            float distance = Vector3.Distance(active.transform.position, context.Point);
            float falloff = 1f - Mathf.Clamp01(distance / Radius);
            if (falloff > 0f) CameraController.Instance.AddShake(Strength * falloff);
        }
    }
}
