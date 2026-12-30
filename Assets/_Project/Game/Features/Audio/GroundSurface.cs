using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>Chọn tiếng bước chân theo tên collider dưới chân. Map không dùng PhysicsMaterial nên dựa vào quy ước đặt tên.</summary>
    public static class GroundSurface
    {
        private const float ProbeHeight = 0.6f;
        private const float ProbeDistance = 2.5f;

        // Xét đá trước gỗ: LavaBridge và Arena_EntranceBridge là cầu đá.
        private static readonly string[] StoneHints =
        {
            "Volcan", "Lava", "Arena", "Forge", "Ruins", "Pav", "Floor", "Plaza", "Avenue", "Forecourt", "Steps", "Stairs", "Rock", "Stone", "Islet_SouthWest"
        };
        private static readonly string[] WoodHints = { "Bridge", "Wood", "Plank", "Dock", "Log" };

        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        public static string ResolveStepKey(Vector3 feet)
        {
            int count = Physics.RaycastNonAlloc(feet + Vector3.up * ProbeHeight, Vector3.down, Hits, ProbeDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            Collider ground = null;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance >= nearest || Hits[i].collider.GetComponentInParent<ITargetable>() != null) continue;

                nearest = Hits[i].distance;
                ground = Hits[i].collider;
            }

            return ground != null ? KeyForName(ground.name) : SoundKeys.StepGrass;
        }

        public static string KeyForName(string colliderName)
        {
            if (ContainsAny(colliderName, StoneHints)) return SoundKeys.StepStone;
            return ContainsAny(colliderName, WoodHints) ? SoundKeys.StepWood : SoundKeys.StepGrass;
        }

        private static bool ContainsAny(string text, string[] hints)
        {
            foreach (string hint in hints)
            {
                if (text.IndexOf(hint, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }
    }
}
