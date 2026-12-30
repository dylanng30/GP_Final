using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Ground
{
    /// <summary>
    /// Dữ liệu mask của mặt đất, gồm hai lớp ghép thành một texture dùng khi chơi:
    /// lớp nền là đường sinh ra từ mesh, lớp trên là nét vẽ tay. Dựng lại lớp nền không ảnh hưởng tới nét vẽ.
    /// </summary>
    internal static class GroundMask
    {
        public const int Size = 1024;
        public const float WorldSize = 256f;
        public const float PixelsPerMeter = Size / WorldSize;

        public static string MaskPath(string folder) => folder + "/RoadMask.png";
        public static string BasePath(string folder) => folder + "/RoadMask_Base.png";
        public static string PaintPath(string folder) => folder + "/RoadMask_Paint.png";

        /// <summary>Đọc thẳng từ file để không phụ thuộc thiết lập nén của importer. Trả về null nếu chưa có file.</summary>
        public static Color32[] Load(string path)
        {
            if (!File.Exists(path)) return null;

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes(path));
            Color32[] pixels = texture.width == Size && texture.height == Size ? texture.GetPixels32() : null;
            Object.DestroyImmediate(texture);
            if (pixels == null) Debug.LogError($"[Ground] {path} phải có kích thước {Size}x{Size}.");
            return pixels;
        }

        public static void WritePng(string path, Color32[] pixels)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        /// <summary>
        /// Ghép một điểm. Lớp vẽ: R đất (đã nhân độ phủ), G đá, B cỏ, A độ phủ lên lớp nền.
        /// Lớp nền: R đường, A bóng tĩnh. Kết quả: R đất, G đá, B cỏ, A bóng tĩnh.
        /// </summary>
        public static Color32 Compose(Color32 road, Color32 paint)
        {
            int dirt = (road.r * (255 - paint.a) + 127) / 255 + paint.r;
            return new Color32((byte)Mathf.Min(dirt, 255), paint.g, paint.b, road.a);
        }

        /// <summary>Chép bóng tĩnh đã bake sang lớp đường vừa dựng lại.</summary>
        public static void CopyShade(Color32[] from, Color32[] to)
        {
            if (from == null) return;
            for (int i = 0; i < to.Length; i++) to[i].a = from[i].a;
        }

        public static Color32[] Compose(Color32[] road, Color32[] paint)
        {
            var result = new Color32[road.Length];
            for (int i = 0; i < result.Length; i++) result[i] = Compose(road[i], paint != null ? paint[i] : default);
            return result;
        }

        public static Texture2D SaveComposite(string folder, Color32[] road, Color32[] paint) =>
            GroundBuilder.SaveTexture(MaskPath(folder), Compose(road, paint), Size, TextureWrapMode.Clamp,
                TextureImporterFormat.BC7, TextureImporterFormat.ASTC_6x6);
    }
}
