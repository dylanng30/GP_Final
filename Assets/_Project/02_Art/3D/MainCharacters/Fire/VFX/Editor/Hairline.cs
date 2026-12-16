using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.VFXs.Editor
{
    /// <summary>
    /// Đường viền nơi tóc gốc chạm da, đọc từ FBX trong không gian Head bone (mét).
    /// Dùng để dựng vỏ lửa phủ kín viền tóc rồi cắm xuống da, và để đặt chân các lọn lửa.
    /// </summary>
    internal sealed class Hairline
    {
        private const string Model = "Assets/_Project/02_Art/3D/MainCharacters/Fire/2711_Fire_rig_anim.fbx";
        private const string MeshFolder = "Assets/_Project/02_Art/3D/MainCharacters/Fire/VFX/Meshes";
        private const string HeadBone = "Head";

        private readonly List<Vector3> _hair = new List<Vector3>();
        private readonly List<float> _loose = new List<float>();
        private readonly List<int> _hairTriangles = new List<int>();
        private readonly Vector3[] _skin;
        private readonly int[] _skinTriangles;

        private readonly List<int> _loop;
        private readonly Vector3[] _normals;
        private readonly Vector3[] _outward;
        private readonly float[] _distance;

        public Hairline()
        {
            GameObject character = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
            try
            {
                character.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Transform head = Find(character.transform, HeadBone);
                ReadHair(Bake(character, "CHIBI_Retopo_Hair", head, out int[] hairTriangles, out float[] loose), hairTriangles, loose);
                _skin = Bake(character, "CHIBI_Retopo_Head_1", head, out _skinTriangles, out _);
            }
            finally
            {
                Object.DestroyImmediate(character);
            }

            _loop = FindLoop();
            int count = _loop.Count;
            _normals = new Vector3[count];
            _outward = new Vector3[count];
            _distance = new float[count + 1];

            for (int i = 0; i < count; i++) _normals[i] = SkinNormal(_hair[_loop[i]]);
            Smooth(_normals);

            int front = 0;
            for (int i = 0; i < count; i++)
            {
                Vector3 tangent = P(i + 1) - P(i - 1);
                _outward[i] = Vector3.Cross(tangent, _normals[i]).normalized;
                _distance[i + 1] = _distance[i] + (P(i + 1) - P(i)).magnitude;
                if (P(i).z > P(front).z) front = i;
            }
            // Ở giữa trán, "ra ngoài tóc" nghĩa là hướng xuống.
            if (_outward[front].y > 0f)
            {
                for (int i = 0; i < count; i++) _outward[i] = -_outward[i];
            }
            Smooth(_outward);
        }

        private Vector3 P(int i) => _hair[_loop[(i % _loop.Count + _loop.Count) % _loop.Count]];

        /// <summary>Điểm trên đường chân tóc theo tỉ lệ chiều dài 0..1.</summary>
        public void At(float t, out Vector3 point, out Vector3 normal, out Vector3 outward, out float loose)
        {
            int count = _loop.Count;
            float target = Mathf.Repeat(t, 1f) * _distance[count];
            int i = 0;
            while (i < count - 1 && _distance[i + 1] < target) i++;
            int next = (i + 1) % count;
            float k = Mathf.InverseLerp(_distance[i], _distance[i + 1], target);
            point = Vector3.Lerp(P(i), P(next), k);
            normal = Vector3.Slerp(_normals[i], _normals[next], k).normalized;
            outward = Vector3.Slerp(_outward[i], _outward[next], k).normalized;
            loose = Mathf.Lerp(_loose[_loop[i]], _loose[_loop[next]], k);
        }

        /// <summary>Đặt điểm lên mặt da, bắn dọc pháp tuyến trong phạm vi 3 cm.</summary>
        public void Skin(ref Vector3 point, Vector3 normal)
        {
            Vector3 origin = point + normal * 0.03f;
            float best = 0.06f;
            bool hit = false;
            for (int i = 0; i < _skinTriangles.Length; i += 3)
            {
                Vector3 a = _skin[_skinTriangles[i]];
                Vector3 e1 = _skin[_skinTriangles[i + 1]] - a, e2 = _skin[_skinTriangles[i + 2]] - a;
                Vector3 p = Vector3.Cross(-normal, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-10f) continue;
                Vector3 s = origin - a;
                float u = Vector3.Dot(s, p) / det;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float w = Vector3.Dot(-normal, q) / det;
                if (w < 0f || u + w > 1f) continue;
                float distance = Vector3.Dot(e2, q) / det;
                if (distance < 0f || distance >= best) continue;
                best = distance;
                hit = true;
            }
            if (hit) point = origin - normal * best;
        }

        /// <summary>Vỏ lửa: toàn bộ mặt tóc phồng ra, mép nối tiếp xuống dưới da nên không còn khe hở.</summary>
        public Mesh BuildShell()
        {
            const float inflate = 0.010f;
            string path = MeshFolder + "/SM_FireHair_Shell.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.name = "SM_FireHair_Shell";

            mesh.SetVertices(_hair);
            mesh.SetTriangles(_hairTriangles, 0);
            mesh.RecalculateNormals();
            Vector3[] hairNormals = mesh.normals;

            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>(_hairTriangles);
            for (int i = 0; i < _hair.Count; i++)
            {
                vertices.Add(_hair[i] + hairNormals[i] * inflate);
                uv.Add(new Vector2(Cover(_hair[i], _loose[i]), 0f));
            }

            int count = _loop.Count;
            for (int i = 0; i < count; i++) vertices[_loop[i]] = P(i) + _outward[i] * 0.009f + _normals[i] * 0.007f;

            int skirt = vertices.Count;
            for (int i = 0; i < count; i++)
            {
                float loose = _loose[_loop[i]];
                Vector3 p = P(i) + _outward[i] * 0.016f;
                Skin(ref p, _normals[i]);
                // Da gáy còn theo xương Neck nên cần cắm sâu hơn.
                vertices.Add(p - _normals[i] * (0.008f + 0.02f * loose));
                uv.Add(new Vector2(Cover(P(i), loose), 0f));
            }
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                int a = _loop[i], b = _loop[next], c = skirt + i, d = skirt + next;
                // _loop theo chiều cạnh của tam giác tóc nên cạnh chung phải đi ngược lại.
                triangles.Add(b); triangles.Add(a); triangles.Add(c);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>Mức vỏ được ưu tiên vẽ đè lên tóc: vùng gáy trượt theo Neck/UpperChest khi nhân vật cử động.</summary>
        private static float Cover(Vector3 p, float loose)
        {
            float nape = Mathf.InverseLerp(-0.01f, -0.05f, p.z) * Mathf.InverseLerp(0.26f, 0.18f, p.y);
            // Tóc sau tai phải nằm sau vành tai, không được kéo lên trước.
            float awayFromEar = Mathf.InverseLerp(0.175f, 0.135f, Mathf.Abs(p.x));
            return Mathf.Clamp01(Mathf.Max(loose * 8f, nape)) * awayFromEar;
        }

        // ---------------------------------------------------------------- Đọc mesh

        private static Vector3[] Bake(GameObject character, string name, Transform head, out int[] triangles, out float[] loose)
        {
            var renderer = Find(character.transform, name).GetComponent<SkinnedMeshRenderer>();
            var baked = new Mesh();
            renderer.BakeMesh(baked, true);
            Matrix4x4 toHead = Matrix4x4.TRS(head.position, head.rotation, Vector3.one).inverse * renderer.transform.localToWorldMatrix;
            Vector3[] vertices = baked.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = toHead.MultiplyPoint3x4(vertices[i]);
            triangles = baked.triangles;
            Object.DestroyImmediate(baked);

            BoneWeight[] weights = renderer.sharedMesh.boneWeights;
            int headIndex = System.Array.IndexOf(renderer.bones, head);
            loose = new float[vertices.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                float onHead = 0f;
                if (w.boneIndex0 == headIndex) onHead += w.weight0;
                if (w.boneIndex1 == headIndex) onHead += w.weight1;
                if (w.boneIndex2 == headIndex) onHead += w.weight2;
                if (w.boneIndex3 == headIndex) onHead += w.weight3;
                loose[i] = Mathf.Clamp01(1f - onHead);
            }
            return vertices;
        }

        private void ReadHair(Vector3[] vertices, int[] triangles, float[] loose)
        {
            var weld = new Dictionary<Vector3Int, int>();
            var remap = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3Int key = Vector3Int.RoundToInt(vertices[i] * 5000f);
                if (!weld.TryGetValue(key, out int index))
                {
                    index = _hair.Count;
                    weld.Add(key, index);
                    _hair.Add(vertices[i]);
                    _loose.Add(loose[i]);
                }
                remap[i] = index;
            }
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = remap[triangles[i]], b = remap[triangles[i + 1]], c = remap[triangles[i + 2]];
                if (a == b || b == c || a == c) continue;
                _hairTriangles.Add(a);
                _hairTriangles.Add(b);
                _hairTriangles.Add(c);
            }
        }

        /// <summary>Vòng biên dài nhất của mesh tóc.</summary>
        private List<int> FindLoop()
        {
            var edges = new HashSet<(int, int)>();
            for (int i = 0; i < _hairTriangles.Count; i += 3)
            for (int k = 0; k < 3; k++) edges.Add((_hairTriangles[i + k], _hairTriangles[i + (k + 1) % 3]));

            var next = new Dictionary<int, int>();
            foreach ((int a, int b) in edges)
            {
                if (!edges.Contains((b, a))) next[a] = b;
            }

            var best = new List<int>();
            var visited = new HashSet<int>();
            foreach (int start in next.Keys)
            {
                var loop = new List<int>();
                int current = start;
                while (visited.Add(current))
                {
                    loop.Add(current);
                    if (!next.TryGetValue(current, out current)) break;
                }
                if (loop.Count > best.Count) best = loop;
            }
            return best;
        }

        private Vector3 SkinNormal(Vector3 point)
        {
            // Trung bình pháp tuyến các tam giác da trong bán kính 3 cm, ưu tiên gần.
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < _skinTriangles.Length; i += 3)
            {
                Vector3 a = _skin[_skinTriangles[i]], b = _skin[_skinTriangles[i + 1]], c = _skin[_skinTriangles[i + 2]];
                float distance = ((a + b + c) / 3f - point).magnitude;
                if (distance > 0.03f) continue;
                sum += Vector3.Cross(b - a, c - a).normalized * (0.03f - distance);
            }
            Vector3 radial = (point - new Vector3(0f, 0.2f, 0f)).normalized;
            return (sum.normalized + radial * 0.5f).normalized;
        }

        private static void Smooth(Vector3[] values)
        {
            int count = values.Length;
            for (int pass = 0; pass < 2; pass++)
            {
                var copy = (Vector3[])values.Clone();
                for (int i = 0; i < count; i++)
                    values[i] = (copy[(i + count - 1) % count] + copy[i] * 2f + copy[(i + 1) % count]).normalized;
            }
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name) return child;
            }
            throw new MissingReferenceException($"Không tìm thấy '{name}' trong {Model}");
        }
    }
}
