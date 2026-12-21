using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.VFXs
{
    /// <summary>Hình dáng sóng lướt. Gốc tọa độ là chân nhân vật, +Z là hướng di chuyển.</summary>
    [Serializable]
    public struct WaterSurfShape
    {
        [Tooltip("Bề ngang lòng sóng (m).")]
        [Range(0.2f, 4f)] public float width;
        [Tooltip("Chiều cao đỉnh sóng phía sau (m).")]
        [Range(0.3f, 4f)] public float height;
        [Tooltip("Chiều dài từ mũi sóng tới điểm xa nhất phía sau (m).")]
        [Range(0.5f, 6f)] public float length;
        [Tooltip("Nhân với góc của Curl. 0 = sóng gần như phẳng, 1 = đúng dáng của Curl.")]
        [Range(0f, 1.2f)] public float curvature;
        [Tooltip("Độ xoắn lệch ngang của ngọn sóng (m), giúp ngọn vòng qua bên cạnh đuôi.")]
        [Range(-1.5f, 1.5f)] public float twist;
        [Tooltip("Mũi sóng nằm trước chân nhân vật bao xa (m).")]
        [Range(-1f, 2f)] public float frontOffset;
        [Tooltip("Góc của dòng nước dọc theo sóng (độ) khi Curvature = 1. 0 = chảy ngang ra sau, 90 = dựng đứng.")]
        public AnimationCurve curl;

        public static WaterSurfShape Default => new WaterSurfShape
        {
            width = 1.35f,
            height = 1.15f,
            length = 2.8f,
            curvature = 1f,
            twist = 0.15f,
            frontOffset = 0.95f,
            // Nâng dưới thân, dựng lên sau đuôi rồi ngả dần về ngang để ngọn vuốt ra sau.
            curl = SmoothCurve(
                new Keyframe(0f, 1f), new Keyframe(0.25f, 5f), new Keyframe(0.42f, 18f), new Keyframe(0.56f, 48f),
                new Keyframe(0.68f, 72f), new Keyframe(0.80f, 62f), new Keyframe(0.92f, 30f), new Keyframe(1f, 5f))
        };

        private static AnimationCurve SmoothCurve(params Keyframe[] keys)
        {
            var curve = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) curve.SmoothTangents(i, 0f);
            return curve;
        }
    }

    /// <summary>Sinh mesh cho sóng chính, các dải nước và tập điểm phun hạt, tất cả bám cùng một đường cong.</summary>
    public static class WaterSurfMeshBuilder
    {
        private const int SpineCount = 129;
        private const float BaseHeight = 0.05f;

        private struct Frame
        {
            public Vector3 Position;
            public Vector3 Tangent;
            public Vector3 Side;
            public Vector3 Up;
            public float Distance;
        }

        /// <summary>Một lớp mặt nước quét theo đường cong, tiết diện hình máng.</summary>
        private struct Sheet
        {
            public float End;
            public float Width;
            public float Depth;
            public float Lift;
            public float Seed;
            public float Layer;
            public int Rows;
            public int Columns;
        }

        private struct Ribbon
        {
            public float Start;
            public float End;
            public float Radius;
            public float Angle;
            public float Spin;
            public float Width;
        }

        // Đế thấp và rộng vẽ trước, sóng chính, rồi lõi sáng: ba lớp chồng nhau tạo cảm giác có khối nước.
        private static readonly Sheet[] Sheets =
        {
            new Sheet { End = 0.66f, Width = 1.34f, Depth = 0.30f, Lift = -0.03f, Seed = 5f, Layer = 1f, Rows = 64, Columns = 12 },
            new Sheet { End = 1.00f, Width = 1.00f, Depth = 1.00f, Lift = 0.00f, Seed = 1f, Layer = 0f, Rows = 128, Columns = 18 },
            new Sheet { End = 0.90f, Width = 0.60f, Depth = 0.62f, Lift = 0.05f, Seed = 9f, Layer = 2f, Rows = 80, Columns = 10 }
        };

        private static readonly Ribbon[] Ribbons =
        {
            new Ribbon { Start = 0.10f, End = 0.98f, Radius = 0.30f, Angle = 200f, Spin = 150f, Width = 0.030f },
            // Dải này và dải cuối vắt ngược chiều nhau qua phía trên đuôi; chỉ đi nửa vòng trên để không chạm đất.
            new Ribbon { Start = 0.26f, End = 0.90f, Radius = 0.34f, Angle = -88f, Spin = 300f, Width = 0.026f },
            new Ribbon { Start = 0.38f, End = 1.00f, Radius = 0.24f, Angle = 250f, Spin = 70f, Width = 0.038f },
            new Ribbon { Start = 0.05f, End = 0.62f, Radius = 0.46f, Angle = 10f, Spin = 60f, Width = 0.018f },
            new Ribbon { Start = 0.05f, End = 0.58f, Radius = 0.48f, Angle = 170f, Spin = -60f, Width = 0.020f },
            new Ribbon { Start = 0.34f, End = 0.96f, Radius = 0.29f, Angle = 289f, Spin = -290f, Width = 0.018f }
        };

        public static void BuildWave(Mesh mesh, in WaterSurfShape shape)
        {
            Frame[] spine = BuildSpine(shape);
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var metric = new List<Vector2>();
            var layer = new List<Vector2>();
            var triangles = new List<int>();

            foreach (Sheet sheet in Sheets)
            {
                int first = vertices.Count;
                for (int row = 0; row <= sheet.Rows; row++)
                {
                    float t = (float)row / sheet.Rows;
                    float u = t * sheet.End;
                    Frame frame = Sample(spine, u);
                    // Lớp ngắn hơn phải tự thon về 0 ở cuối, không được cụt ngang.
                    float taper = sheet.End < 1f ? Mathf.Sqrt(Mathf.Clamp01((1f - t) * 3f)) : 1f;
                    float halfWidth = HalfWidth(u) * shape.width * 0.5f * sheet.Width * taper;
                    float depth = Depth(u) * shape.height * sheet.Depth * taper;
                    float edgeLength = Mathf.Sqrt(halfWidth * halfWidth + depth * depth);

                    for (int column = 0; column <= sheet.Columns; column++)
                    {
                        float v = 2f * column / sheet.Columns - 1f;
                        float a = Mathf.Abs(v);
                        // Máng cong, mép hơi bẻ ra ngoài như môi sóng.
                        float x = v * halfWidth * (0.88f + 0.12f * a * a);
                        float y = depth * Mathf.Pow(a, 2.1f) + sheet.Lift * Mathf.Min(1f, halfWidth * 8f);
                        vertices.Add(frame.Position + frame.Side * x + frame.Up * y);
                        uv.Add(new Vector2(u, v));
                        metric.Add(new Vector2(frame.Distance, edgeLength));
                        layer.Add(new Vector2(sheet.Seed, sheet.Layer));
                    }
                }
                AddGrid(triangles, first, sheet.Rows, sheet.Columns);
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, metric);
            mesh.SetUVs(2, layer);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            ExpandBounds(mesh);
        }

        public static void BuildRibbons(Mesh mesh, in WaterSurfShape shape)
        {
            const int rows = 72;
            Frame[] spine = BuildSpine(shape);
            var vertices = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uv = new List<Vector2>();
            var metric = new List<Vector2>();
            var seeds = new List<Vector2>();
            var triangles = new List<int>();

            for (int i = 0; i < Ribbons.Length; i++)
            {
                Ribbon ribbon = Ribbons[i];
                int first = vertices.Count;
                for (int row = 0; row <= rows; row++)
                {
                    float t = (float)row / rows;
                    float u = Mathf.Lerp(ribbon.Start, ribbon.End, t);
                    Vector3 point = RibbonPoint(spine, shape, ribbon, u, out float distance);
                    Vector3 ahead = RibbonPoint(spine, shape, ribbon, u + 0.004f, out _);
                    Vector3 behind = RibbonPoint(spine, shape, ribbon, u - 0.004f, out _);
                    Vector3 tangent = (ahead - behind).normalized;
                    // Dày nhất ở 1/3 đầu, vuốt nhọn về cuối.
                    float width = ribbon.Width * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f));

                    for (int side = -1; side <= 1; side += 2)
                    {
                        vertices.Add(point);
                        tangents.Add(new Vector4(tangent.x, tangent.y, tangent.z, 1f));
                        uv.Add(new Vector2(t, side));
                        metric.Add(new Vector2(distance, width));
                        seeds.Add(new Vector2(i * 2.17f + 0.6f, u));
                    }
                }
                AddGrid(triangles, first, rows, 1);
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, metric);
            mesh.SetUVs(2, seeds);
            mesh.SetTriangles(triangles, 0);
            ExpandBounds(mesh);
        }

        /// <summary>Điểm phun hạt nằm trên hai mép sóng, pháp tuyến hướng ra ngoài - lên trên - về sau.</summary>
        public static void BuildEmitter(Mesh mesh, in WaterSurfShape shape)
        {
            const int rows = 40;
            Frame[] spine = BuildSpine(shape);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();

            for (int row = 0; row <= rows; row++)
            {
                // Dồn điểm về nửa sau, chừa vùng thân trên nhân vật.
                float u = Mathf.Lerp(0.10f, 0.92f, Mathf.Pow((float)row / rows, 0.8f));
                Frame frame = Sample(spine, u);
                float x = HalfWidth(u) * shape.width * 0.5f * 0.82f;
                float y = Depth(u) * shape.height * 0.62f;
                for (int side = -1; side <= 1; side += 2)
                {
                    vertices.Add(frame.Position + frame.Side * (x * side) + frame.Up * y);
                    normals.Add((frame.Side * (0.8f * side) + frame.Up * 0.35f + frame.Tangent * 0.5f + Vector3.up * 0.35f).normalized);
                }
            }
            AddGrid(triangles, 0, rows, 1);

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        private static Frame[] BuildSpine(in WaterSurfShape shape)
        {
            AnimationCurve curl = shape.curl != null && shape.curl.length > 1 ? shape.curl : WaterSurfShape.Default.curl;
            var points = new Vector2[SpineCount]; // x = ra sau, y = lên
            for (int i = 1; i < SpineCount; i++)
            {
                float angle = curl.Evaluate((i - 0.5f) / (SpineCount - 1)) * shape.curvature * Mathf.Deg2Rad;
                points[i] = points[i - 1] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            float maxBack = 0.001f;
            float maxUp = 0.001f;
            foreach (Vector2 point in points)
            {
                maxBack = Mathf.Max(maxBack, point.x);
                maxUp = Mathf.Max(maxUp, point.y);
            }
            float scaleBack = shape.length / maxBack;
            // Sóng duỗi thẳng không bị kéo giãn vô lý chỉ để đạt đủ chiều cao.
            float scaleUp = Mathf.Min((shape.height - BaseHeight) / maxUp, scaleBack * 2f);

            var spine = new Frame[SpineCount];
            for (int i = 0; i < SpineCount; i++)
            {
                float u = (float)i / (SpineCount - 1);
                spine[i].Position = new Vector3(
                    shape.twist * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 1f, u)),
                    BaseHeight + points[i].y * scaleUp,
                    shape.frontOffset - points[i].x * scaleBack);
                if (i > 0) spine[i].Distance = spine[i - 1].Distance + Vector3.Distance(spine[i].Position, spine[i - 1].Position);
            }

            for (int i = 0; i < SpineCount; i++)
            {
                Vector3 tangent = (spine[Mathf.Min(i + 1, SpineCount - 1)].Position - spine[Mathf.Max(i - 1, 0)].Position).normalized;
                spine[i].Tangent = tangent;
                spine[i].Side = (Vector3.right - tangent * tangent.x).normalized;
                // Luôn hướng vào lòng vòng cuộn.
                spine[i].Up = Vector3.Cross(tangent, spine[i].Side).normalized;
            }
            return spine;
        }

        private static Frame Sample(Frame[] spine, float u)
        {
            float f = Mathf.Clamp01(u) * (SpineCount - 1);
            int i = Mathf.Min((int)f, SpineCount - 2);
            float t = f - i;
            Frame a = spine[i];
            Frame b = spine[i + 1];
            return new Frame
            {
                Position = Vector3.Lerp(a.Position, b.Position, t),
                Tangent = Vector3.Lerp(a.Tangent, b.Tangent, t).normalized,
                Side = Vector3.Lerp(a.Side, b.Side, t).normalized,
                Up = Vector3.Lerp(a.Up, b.Up, t).normalized,
                Distance = Mathf.Lerp(a.Distance, b.Distance, t)
            };
        }

        private static Vector3 RibbonPoint(Frame[] spine, in WaterSurfShape shape, Ribbon ribbon, float u, out float distance)
        {
            Frame frame = Sample(spine, u);
            distance = frame.Distance;
            float angle = (ribbon.Angle + ribbon.Spin * u) * Mathf.Deg2Rad;
            float envelope = Mathf.Sqrt(Mathf.Clamp01(HalfWidth(u))) * shape.width;
            Vector3 point = frame.Position
                            + frame.Side * (Mathf.Cos(angle) * ribbon.Radius * envelope)
                            + frame.Up * (Mathf.Sin(angle) * ribbon.Radius * envelope * 0.8f);
            point.y = Mathf.Max(point.y, BaseHeight);
            return point;
        }

        // Bề ngang và độ sâu máng dọc theo sóng: rộng và dày ở dưới, mảnh dần lên ngọn.
        private static readonly float[] ProfileKeys = { 0f, 0.12f, 0.32f, 0.5f, 0.66f, 0.8f, 0.91f, 1f };
        private static readonly float[] WidthValues = { 0f, 0.40f, 1f, 0.92f, 0.52f, 0.30f, 0.20f, 0f };
        private static readonly float[] DepthValues = { 0f, 0.10f, 0.20f, 0.27f, 0.25f, 0.17f, 0.11f, 0f };

        private static float HalfWidth(float u) => Profile(WidthValues, u);

        private static float Depth(float u) => Profile(DepthValues, u);

        private static float Profile(float[] values, float u)
        {
            float[] keys = ProfileKeys;
            u = Mathf.Clamp01(u);
            int i = 0;
            while (i < keys.Length - 2 && u > keys[i + 1]) i++;

            float span = keys[i + 1] - keys[i];
            float t = (u - keys[i]) / span;
            int last = keys.Length - 1;
            float slopeIn = i > 0 ? (values[i + 1] - values[i - 1]) / (keys[i + 1] - keys[i - 1]) : (values[1] - values[0]) / span;
            float slopeOut = i + 1 < last ? (values[i + 2] - values[i]) / (keys[i + 2] - keys[i]) : (values[last] - values[last - 1]) / span;
            float t2 = t * t;
            float t3 = t2 * t;
            return Mathf.Max(0f, (2f * t3 - 3f * t2 + 1f) * values[i] + (t3 - 2f * t2 + t) * span * slopeIn
                                 + (3f * t2 - 2f * t3) * values[i + 1] + (t3 - t2) * span * slopeOut);
        }

        private static void AddGrid(List<int> triangles, int first, int rows, int columns)
        {
            int stride = columns + 1;
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int a = first + row * stride + column;
                    triangles.Add(a);
                    triangles.Add(a + 1);
                    triangles.Add(a + stride);
                    triangles.Add(a + 1);
                    triangles.Add(a + stride + 1);
                    triangles.Add(a + stride);
                }
            }
        }

        // Shader uốn mesh trong vertex stage nên bounds phải rộng hơn hình gốc.
        private static void ExpandBounds(Mesh mesh)
        {
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(1.4f);
            mesh.bounds = bounds;
        }
    }
}
