using System;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Vùng trên mặt phẳng ngang: hình tròn nếu Radius lớn hơn 0, không thì hình chữ nhật song song trục.</summary>
    [Serializable]
    public struct QuestArea
    {
        public Vector3 Center;
        public float Radius;
        public Vector2 HalfSize;

        public static QuestArea Circle(Vector3 center, float radius) => new QuestArea { Center = center, Radius = radius };

        public static QuestArea Box(float minX, float maxX, float minZ, float maxZ) => new QuestArea
        {
            Center = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f),
            HalfSize = new Vector2((maxX - minX) * 0.5f, (maxZ - minZ) * 0.5f)
        };

        public bool Contains(Vector3 point)
        {
            float x = point.x - Center.x;
            float z = point.z - Center.z;
            if (Radius > 0f) return x * x + z * z <= Radius * Radius;

            return Mathf.Abs(x) <= HalfSize.x && Mathf.Abs(z) <= HalfSize.y;
        }

        public void DrawGizmo(Color color)
        {
            Gizmos.color = color;
            if (Radius > 0f) Gizmos.DrawWireSphere(Center, Radius);
            else Gizmos.DrawWireCube(Center, new Vector3(HalfSize.x * 2f, 4f, HalfSize.y * 2f));
        }
    }
}
