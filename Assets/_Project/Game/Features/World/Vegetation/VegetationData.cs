using System;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Vị trí cỏ, bụi, hoa của một map, chia theo ô vuông. Do tool Tools/Elementia/Vegetation/Bake tạo ra, không sửa tay.
    /// </summary>
    public sealed class VegetationData : ScriptableObject
    {
        /// <summary>Số nấc mật độ: 25, 50, 75, 100%.</summary>
        public const int TierCount = 4;

        [Serializable]
        public struct Prototype
        {
            public string name;
            public Material material;
            public Mesh[] lodMeshes;

            [Tooltip("Tỉ lệ chiều cao màn hình tối thiểu của từng LOD, lấy từ LODGroup gốc")]
            public float[] lodScreenHeights;

            [Tooltip("Kích thước LODGroup gốc ở scale 1")]
            public float size;
        }

        [Serializable]
        public struct Instance
        {
            public Vector3 position;
            public Quaternion rotation;
            public float scale;
        }

        /// <summary>Các cụm cùng loại trong một ô, xếp theo nấc mật độ tăng dần.</summary>
        [Serializable]
        public struct Batch
        {
            public int prototype;

            [Tooltip("Số cụm được vẽ ở từng nấc mật độ (cộng dồn)")]
            public int[] countPerTier;

            public Instance[] instances;
        }

        [Serializable]
        public struct Cell
        {
            public Bounds bounds;
            public Batch[] batches;
        }

        public Prototype[] prototypes = Array.Empty<Prototype>();
        public Cell[] cells = Array.Empty<Cell>();
    }
}
