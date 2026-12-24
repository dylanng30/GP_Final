using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Hero và quái đi xuyên qua nhau, để CharacterController không trèo lên đầu hay đẩy nhau.
    /// Mặt đất, tường vẫn chặn như thường. Đòn đánh không bị ảnh hưởng: skill và cận chiến quét vùng theo LayerMask,
    /// đạn nằm ở layer Default.
    /// </summary>
    public static class ActorCollisionRules
    {
        private const string HeroLayerName = "Hero";
        private const string MonsterLayerName = "Monster";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            int hero = LayerMask.NameToLayer(HeroLayerName);
            int monster = LayerMask.NameToLayer(MonsterLayerName);
            if (hero < 0 || monster < 0)
            {
                Debug.LogError($"[ActorCollisionRules] Thiếu layer {HeroLayerName} hoặc {MonsterLayerName} trong Tags and Layers.");
                return;
            }

            Physics.IgnoreLayerCollision(hero, monster, true);
            Physics.IgnoreLayerCollision(hero, hero, true);
            Physics.IgnoreLayerCollision(monster, monster, true);
        }
    }
}
