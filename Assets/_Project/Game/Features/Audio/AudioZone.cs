using UnityEngine;

namespace Game.Audio
{
    public enum AudioZoneLayer
    {
        Music,
        Ambience
    }

    /// <summary>Vùng hình hộp trên map quyết định nhạc nền hoặc tiếng môi trường. Vùng chồng nhau thì Priority cao thắng.</summary>
    public sealed class AudioZone : MonoBehaviour
    {
        public AudioZoneLayer Layer;
        public AudioClip Clip;
        [Range(0f, 1f)] public float Volume = 0.4f;
        public int Priority;
        [Tooltip("Kích thước theo trục thế giới, tâm là vị trí object. Không xét chiều cao")]
        public Vector2 Size = new Vector2(50f, 50f);

        /// <summary>Khoảng cách ngang từ điểm tới vùng, 0 khi ở trong.</summary>
        public float DistanceTo(Vector3 point)
        {
            Vector3 delta = point - transform.position;
            float x = Mathf.Max(0f, Mathf.Abs(delta.x) - Size.x * 0.5f);
            float z = Mathf.Max(0f, Mathf.Abs(delta.z) - Size.y * 0.5f);
            return Mathf.Sqrt(x * x + z * z);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Layer == AudioZoneLayer.Music ? new Color(1f, 0.6f, 0.2f) : new Color(0.3f, 0.8f, 1f);
            Gizmos.DrawWireCube(transform.position, new Vector3(Size.x, 20f, Size.y));
        }
    }
}
