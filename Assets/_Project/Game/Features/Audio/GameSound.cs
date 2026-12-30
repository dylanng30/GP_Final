using Dylanng;
using Game.Combat.Abilities.Events;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>Cách gọi ngắn cho PlayAudioEvent. Key rỗng thì bỏ qua.</summary>
    public static class GameSound
    {
        public static void Play(string key, Vector3 position)
        {
            if (!string.IsNullOrEmpty(key)) EventBus.Publish(new PlayAudioEvent(key, position));
        }

        /// <summary>Dùng cho âm UI và thông báo, entry trong bank phải bật Is2D.</summary>
        public static void Play2D(string key) => Play(key, Vector3.zero);
    }
}
