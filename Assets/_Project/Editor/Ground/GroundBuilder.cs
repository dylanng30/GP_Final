using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Editor.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game.Editor.Ground
{
    /// <summary>
    /// Dựng mặt đất hiển thị cho đảo làng từ mesh đất gốc: hàn đỉnh cho mượt, chia ô để camera cắt được phần không thấy,
    /// và vẽ các con đường vào một mask thay cho mesh đường nằm đè lên.
    /// Object gốc vẫn bật để giữ collider và dữ liệu tìm đường, chỉ tắt MeshRenderer.
    /// Menu: Tools > Elementia > Ground > Build | Paint | Bake Shadows | Restore Original.
    /// </summary>
    public static class GroundBuilder
    {
        private const string MapRootName = "ELEMENTIA_MAP";
        internal const string GroundName = "Ground_Smooth";
        private const string ArtFolder = "Assets/_Project/02_Art/3D/Environment/Ground";
        internal const string DetailPath = ArtFolder + "/T_GroundDetail.png";
        internal const string MaterialPath = ArtFolder + "/M_Ground_Village.mat";
        internal const string ShaderName = "Game/Environment/GroundBlend";

        private const string GrassSource = "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Ground_Grass_Green_01.png";
        private const string DirtSource = "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Ground_Generic_03.png";
        private const string RockSource = "Assets/Holotna/Mountain/Misc/Ground02.png";

        private const float ChunkSize = 64f;
        private const int DetailSize = 512;
        private const int MaskSupersample = 2;
        private const float RoadBlurRadius = 0.45f;

        // Đá giữ lại chừng này góc cạnh của mặt gốc. Làm mượt hoàn toàn thì vách đá trông như bị nhòe.
        internal const float RockFacet = 0.65f;

        // Màu cỏ ở mép đảo làng chuyển dần sang màu đất rừng trong khoảng này (m).
        private const float SeamBlend = 12f;

        // Mặt đất nằm thấp hơn mặt kia chừng này thì không bao giờ nhìn thấy.
        private const float HiddenDepth = 0.12f;

        /// <summary>
        /// Từ độ cao này trở xuống, sương thấp (VerticalFog) đã che tới mức tối đa ở mọi góc nhìn, nên không cần vẽ đáy đảo.
        /// Nếu hạ hoặc bỏ sương thì phải hạ mức này rồi dựng lại.
        /// </summary>
        internal const float FogLine = -12f;

        // Vách nằm sâu bên trong đảo khác hơn chừng này (m) thì không thấy được từ mép.
        private const float BuriedDistance = 10f;

        // Đường cách mặt đất quá mức này là đoạn bắc qua cầu hoặc suối, không tô xuống đất.
        internal const float MaxRoadGap = 0.6f;

        internal static readonly string[] IslandNames = { "Island_Village", "Island_Mainland" };
        private static readonly string[] RoadPrefixes = { "Path_Village_", "Path_Farm_", "Path_Jungle_" };

        private sealed class Island
        {
            public MeshRenderer renderer;
            public MeshCollider collider;
            public Vector3[] positions;
            public Vector3[] normals;
            public Color[] colors;
            public int[] triangles;
        }

        [MenuItem("Tools/Elementia/Ground/Build")]
        public static void Build()
        {
            if (!TryFindTerrain(out Transform terrain)) return;

            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[Ground] Không tìm thấy shader {ShaderName}.");
                return;
            }

            Physics.SyncTransforms();
            Island[] islands = IslandNames.Select(n => LoadIsland(terrain.Find(n))).ToArray();
            BlendSeam(islands[0], islands[1]);
            MeshRenderer[] roads = Roads(terrain).ToArray();

            Bounds area = islands[0].renderer.bounds;
            foreach (Island island in islands) area.Encapsulate(island.renderer.bounds);
            var maskMin = new Vector2(area.center.x - GroundMask.WorldSize * 0.5f, area.center.z - GroundMask.WorldSize * 0.5f);
            string sceneFolder = terrain.gameObject.scene.path.Replace(".unity", "");

            // Đã có nét vẽ tay thì giữ nguyên vùng phủ cũ, nếu không nét vẽ sẽ bị lệch chỗ khi mép đảo thay đổi.
            var existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (existing != null && File.Exists(GroundMask.PaintPath(sceneFolder))) maskMin = existing.GetVector("_MaskRect");

            GroundPaintWindow.SaveOpenWindow();
            if (!AssetDatabase.IsValidFolder(ArtFolder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(ArtFolder).Replace('\\', '/'), Path.GetFileName(ArtFolder));
            Texture2D detail = AssetDatabase.LoadAssetAtPath<Texture2D>(DetailPath) ?? CreateDetailTexture();
            Color32[] road = RasterizeRoads(roads, islands, maskMin);
            GroundMask.CopyShade(GroundMask.Load(GroundMask.BasePath(sceneFolder)), road);
            GroundMask.WritePng(GroundMask.BasePath(sceneFolder), road);
            Texture2D mask = GroundMask.SaveComposite(sceneFolder, road, GroundMask.Load(GroundMask.PaintPath(sceneFolder)));
            Material material = CreateMaterial(shader, detail, mask, maskMin);
            List<Mesh> chunks = SaveChunks(sceneFolder + "/GroundChunks.asset", islands);

            // Dùng lại object cũ để không mất dữ liệu occlusion và các thiết lập đã chỉnh trên từng ô.
            Transform holder = terrain.Find(GroundName);
            if (holder == null)
            {
                holder = new GameObject(GroundName).transform;
                holder.SetParent(terrain, false);
            }
            holder.gameObject.SetActive(true);
            foreach (Transform stale in holder.Cast<Transform>().Where(t => chunks.All(m => m.name != t.name)).ToArray())
            {
                Object.DestroyImmediate(stale.gameObject);
            }
            foreach (Mesh mesh in chunks)
            {
                Transform existingChunk = holder.Find(mesh.name);
                GameObject chunk = existingChunk != null ? existingChunk.gameObject : new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                chunk.layer = LayerMask.NameToLayer("Ground");
                chunk.transform.SetParent(holder, false);
                chunk.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = chunk.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            SetOriginalVisible(terrain, false);
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            GroundPaintWindow.ReloadOpenWindow();
            Debug.Log($"[Ground] Đã dựng {chunks.Count} ô đất, {chunks.Sum(m => m.vertexCount)} đỉnh, {chunks.Sum(m => m.GetIndexCount(0)) / 3} tam giác "
                + $"(gốc {islands.Sum(i => i.triangles.Length)} đỉnh, {islands.Sum(i => i.triangles.Length) / 3} tam giác), gộp {roads.Length} con đường.");
        }

        [MenuItem("Tools/Elementia/Ground/Restore Original")]
        public static void RestoreOriginal()
        {
            if (!TryFindTerrain(out Transform terrain)) return;

            Transform holder = terrain.Find(GroundName);
            if (holder != null) holder.gameObject.SetActive(false);
            SetOriginalVisible(terrain, true);
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        }

        internal static bool TryFindTerrain(out Transform terrain)
        {
            terrain = null;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Ground] Hãy thoát Play Mode trước.");
                return false;
            }

            GameObject root = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(go => go.name == MapRootName);
            terrain = root != null ? root.transform.Find("Terrain") : null;
            if (terrain == null) Debug.LogError($"[Ground] Scene đang mở không có {MapRootName}/Terrain.");
            return terrain != null;
        }

        private static IEnumerable<MeshRenderer> Roads(Transform terrain) =>
            terrain.Find("Roads").GetComponentsInChildren<MeshRenderer>().Where(r => RoadPrefixes.Any(r.name.StartsWith));

        private static void SetOriginalVisible(Transform terrain, bool visible)
        {
            foreach (MeshRenderer renderer in IslandNames.Select(n => terrain.Find(n).GetComponent<MeshRenderer>()).Concat(Roads(terrain)))
            {
                renderer.enabled = visible;
            }
        }

        // ---------------- Mesh ----------------

        private static Island LoadIsland(Transform source)
        {
            Mesh mesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = source.GetComponent<MeshRenderer>();
            Texture2D palette = LoadPixels(AssetDatabase.GetAssetPath(renderer.sharedMaterial.GetTexture("_BaseMap")));
            Vector3[] rawPositions = mesh.vertices;
            Vector2[] uv = mesh.uv;
            int[] rawTriangles = mesh.triangles;

            // Mesh gốc tách riêng đỉnh cho từng tam giác. Hàn các đỉnh trùng chỗ rồi lấy trung bình pháp tuyến và màu theo diện tích.
            var indices = new Dictionary<Vector3Int, int>();
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var weights = new List<float>();
            var triangles = new int[rawTriangles.Length];
            for (int i = 0; i < rawTriangles.Length; i += 3)
            {
                Vector3 a = source.TransformPoint(rawPositions[rawTriangles[i]]);
                Vector3 b = source.TransformPoint(rawPositions[rawTriangles[i + 1]]);
                Vector3 c = source.TransformPoint(rawPositions[rawTriangles[i + 2]]);
                Vector3 cross = Vector3.Cross(b - a, c - a);
                float area = Mathf.Max(cross.magnitude, 1e-5f);
                Vector2 center = (uv[rawTriangles[i]] + uv[rawTriangles[i + 1]] + uv[rawTriangles[i + 2]]) / 3f;
                Color color = palette.GetPixelBilinear(center.x, center.y);
                color.a = color.g > color.r && color.g > color.b * 1.15f ? 1f : 0f;

                for (int k = 0; k < 3; k++)
                {
                    Vector3 position = k == 0 ? a : k == 1 ? b : c;
                    Vector3Int key = Vector3Int.RoundToInt(position * 200f);
                    if (!indices.TryGetValue(key, out int index))
                    {
                        index = positions.Count;
                        indices.Add(key, index);
                        positions.Add(position);
                        normals.Add(Vector3.zero);
                        colors.Add(Color.clear);
                        weights.Add(0f);
                    }
                    normals[index] += cross;
                    colors[index] += color * area;
                    weights[index] += area;
                    triangles[i + k] = index;
                }
            }
            Object.DestroyImmediate(palette);

            for (int i = 0; i < positions.Count; i++)
            {
                normals[i] = normals[i].normalized;
                colors[i] /= weights[i];
            }
            return new Island
            {
                renderer = renderer,
                collider = source.GetComponent<MeshCollider>(),
                positions = positions.ToArray(),
                normals = normals.ToArray(),
                colors = colors.ToArray(),
                triangles = triangles,
            };
        }

        /// <summary>Đảo làng nằm đè lên đất rừng. Cho màu cỏ sát mép làng ngả dần theo đất rừng để không lộ đường ranh.</summary>
        private static void BlendSeam(Island top, Island surrounding)
        {
            int[] visible = Enumerable.Range(0, surrounding.positions.Length)
                .Where(i => surrounding.colors[i].a > 0.5f && !TryGetHeight(surrounding.positions[i], top.collider, out _)).ToArray();
            for (int i = 0; i < top.positions.Length; i++)
            {
                if (top.colors[i].a < 0.5f) continue;

                Vector3 position = top.positions[i];
                float nearest = float.MaxValue;
                int match = -1;
                foreach (int j in visible)
                {
                    float dx = surrounding.positions[j].x - position.x, dz = surrounding.positions[j].z - position.z;
                    float sqrDistance = dx * dx + dz * dz;
                    if (sqrDistance >= nearest) continue;

                    nearest = sqrDistance;
                    match = j;
                }
                if (match < 0) continue;

                float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Sqrt(nearest) / SeamBlend);
                top.colors[i] = Color.Lerp(top.colors[i], surrounding.colors[match], weight);
            }
        }

        private static List<Mesh> SaveChunks(string path, Island[] islands)
        {
            var groups = new SortedDictionary<(int x, int z), List<(int island, int triangle)>>();
            for (int s = 0; s < islands.Length; s++)
            {
                Island island = islands[s];
                bool[] hidden = island.positions.Select(p => islands.Any(o => o != island && IsBelow(p, o.collider))).ToArray();
                for (int t = 0; t < island.triangles.Length; t += 3)
                {
                    int a = island.triangles[t], b = island.triangles[t + 1], c = island.triangles[t + 2];
                    // Chỉ bỏ mặt đất ngửa lên. Vách và đáy đảo tuy nằm dưới mặt kia nhưng vẫn thấy được từ bên ngoài.
                    Vector3 face = Vector3.Cross(island.positions[b] - island.positions[a], island.positions[c] - island.positions[a]);
                    if (hidden[a] && hidden[b] && hidden[c] && face.normalized.y > 0.5f) continue;
                    if (IsBelowFog(island.positions[a], island.positions[b], island.positions[c])) continue;
                    if (hidden[a] && hidden[b] && hidden[c] && islands.Any(o => o != island && IsBuried(island.positions[a], o.collider))) continue;

                    Vector3 center = (island.positions[a] + island.positions[b] + island.positions[c]) / 3f;
                    var key = (Mathf.FloorToInt(center.x / ChunkSize), Mathf.FloorToInt(center.z / ChunkSize));
                    if (!groups.TryGetValue(key, out var list)) groups.Add(key, list = new List<(int, int)>());
                    list.Add((s, t));
                }
            }

            // Ghi đè lên mesh cũ cùng tên để giữ nguyên tham chiếu từ scene.
            var stale = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(m => m.name);
            // Unity đặt lại tên object chính theo tên file, nên cần một mesh rỗng giữ vai trò đó thay cho một ô đất.
            string fileName = Path.GetFileNameWithoutExtension(path);
            if (!stale.Remove(fileName, out _))
            {
                var main = new Mesh { name = fileName };
                if (stale.Count > 0) AssetDatabase.AddObjectToAsset(main, path);
                else AssetDatabase.CreateAsset(main, path);
                AssetDatabase.SetMainObject(main, path);
            }
            var meshes = new List<Mesh>();
            foreach (var group in groups)
            {
                Mesh mesh = CreateChunk($"Ground_{group.Key.x}_{group.Key.z}", islands, group.Value);
                if (stale.Remove(mesh.name, out Mesh saved))
                {
                    mesh = MeshAssets.Overwrite(saved, mesh);
                }
                else AssetDatabase.AddObjectToAsset(mesh, path);

                meshes.Add(mesh);
            }
            foreach (Mesh mesh in stale.Values) Object.DestroyImmediate(mesh, true);
            AssetDatabase.SaveAssets();
            return meshes;
        }

        private static Mesh CreateChunk(string name, Island[] islands, List<(int island, int triangle)> source)
        {
            var remap = new Dictionary<(int, int), int>();
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color32>();
            var triangles = new List<int>(source.Count * 3);
            foreach (var (s, t) in source)
            {
                Island island = islands[s];
                int a = island.triangles[t], b = island.triangles[t + 1], c = island.triangles[t + 2];
                bool isRock = island.colors[a].a + island.colors[b].a + island.colors[c].a < 1.5f;
                Vector3 face = Vector3.Cross(island.positions[b] - island.positions[a], island.positions[c] - island.positions[a]).normalized;
                for (int k = 0; k < 3; k++)
                {
                    int vertex = island.triangles[t + k];
                    if (isRock || !remap.TryGetValue((s, vertex), out int index))
                    {
                        index = positions.Count;
                        if (!isRock) remap.Add((s, vertex), index);
                        positions.Add(island.positions[vertex]);
                        normals.Add(isRock ? Vector3.Slerp(island.normals[vertex], face, RockFacet) : island.normals[vertex]);
                        colors.Add(island.colors[vertex]);
                    }
                    triangles.Add(index);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            MeshUtility.Optimize(mesh);
            return mesh;
        }

        internal static bool IsBelowFog(Vector3 a, Vector3 b, Vector3 c) => Mathf.Max(a.y, b.y, c.y) < FogLine;

        /// <summary>Điểm được đảo kia phủ kín ở mọi hướng xung quanh.</summary>
        internal static bool IsBuried(Vector3 point, Collider other) =>
            Enumerable.Range(0, 8).All(i => IsBelow(point + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * BuriedDistance, other));

        internal static bool IsBelow(Vector3 point, Collider other) =>
            TryGetHeight(point, other, out float height) && height > point.y + HiddenDepth;

        internal static bool TryGetHeight(Vector3 point, Collider ground, out float height)
        {
            bool isHit = ground.Raycast(new Ray(new Vector3(point.x, 100f, point.z), Vector3.down), out RaycastHit hit, 200f);
            height = hit.point.y;
            return isHit;
        }

        // ---------------- Textures ----------------

        /// <summary>Vẽ các mesh đường vào lưới của mask. Đây là lớp nền, nét vẽ tay nằm ở lớp riêng.</summary>
        private static Color32[] RasterizeRoads(MeshRenderer[] roads, Island[] islands, Vector2 min)
        {
            const int size = GroundMask.Size * MaskSupersample;
            const float pixelsPerMeter = size / GroundMask.WorldSize;
            var coverage = new float[size * size];
            foreach (MeshRenderer road in roads)
            {
                Mesh mesh = road.GetComponent<MeshFilter>().sharedMesh;
                Vector3[] world = mesh.vertices.Select(road.transform.TransformPoint).ToArray();
                int[] triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = world[triangles[i]], b = world[triangles[i + 1]], c = world[triangles[i + 2]];
                    Vector3 center = (a + b + c) / 3f;
                    float ground = float.MinValue;
                    foreach (Island island in islands)
                    {
                        if (TryGetHeight(center, island.collider, out float height)) ground = Mathf.Max(ground, height);
                    }
                    if (Mathf.Abs(ground - center.y) > MaxRoadGap) continue;

                    FillTriangle(coverage, size, ToPixel(a), ToPixel(b), ToPixel(c));
                }
            }

            // Ba lần làm mờ hộp gần bằng mờ Gauss, cho mép đường chuyển dần.
            int radius = Mathf.Max(1, Mathf.RoundToInt(RoadBlurRadius * pixelsPerMeter / 2f));
            for (int i = 0; i < 3; i++) coverage = BoxBlur(BoxBlur(coverage, size, radius, 1, size), size, radius, size, 1);

            var pixels = new Color32[GroundMask.Size * GroundMask.Size];
            for (int y = 0; y < GroundMask.Size; y++)
            {
                for (int x = 0; x < GroundMask.Size; x++)
                {
                    float sum = 0f;
                    for (int dy = 0; dy < MaskSupersample; dy++)
                    {
                        for (int dx = 0; dx < MaskSupersample; dx++) sum += coverage[(y * MaskSupersample + dy) * size + x * MaskSupersample + dx];
                    }
                    byte value = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(sum / (MaskSupersample * MaskSupersample)));
                    pixels[y * GroundMask.Size + x] = new Color32(value, value, value, 255);
                }
            }
            return pixels;

            Vector2 ToPixel(Vector3 p) => (new Vector2(p.x, p.z) - min) * pixelsPerMeter;
        }

        internal static void FillTriangle(float[] target, int size, Vector2 a, Vector2 b, Vector2 c)
        {
            float area = Cross(b - a, c - a);
            if (Mathf.Abs(area) < 1e-6f) return;

            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x))), maxX = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x)));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y))), maxY = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float u = Cross(b - a, p - a) / area, v = Cross(c - b, p - b) / area, w = Cross(a - c, p - c) / area;
                    if (u >= -0.001f && v >= -0.001f && w >= -0.001f) target[y * size + x] = 1f;
                }
            }
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>Làm mờ một chiều bằng tổng trượt. <paramref name="step"/> là bước giữa hai ô liền nhau, <paramref name="lineStep"/> là bước giữa hai dòng.</summary>
        internal static float[] BoxBlur(float[] source, int size, int radius, int step, int lineStep)
        {
            var result = new float[source.Length];
            float scale = 1f / (radius * 2 + 1);
            for (int line = 0; line < size; line++)
            {
                int start = line * lineStep;
                float sum = 0f;
                for (int i = -radius; i <= radius; i++) sum += source[start + Mathf.Clamp(i, 0, size - 1) * step];
                for (int i = 0; i < size; i++)
                {
                    result[start + i * step] = sum * scale;
                    sum += source[start + Mathf.Min(i + radius + 1, size - 1) * step] - source[start + Mathf.Max(i - radius, 0) * step];
                }
            }
            return result;
        }

        /// <summary>Gộp độ sáng của texture cỏ, đất, đá vào ba kênh. Màu lấy từ đỉnh nên chỉ cần độ sáng, quanh mức 0.5.</summary>
        private static Texture2D CreateDetailTexture()
        {
            float[] grass = LoadDetail(GrassSource), dirt = LoadDetail(DirtSource), rock = LoadDetail(RockSource);
            var pixels = new Color32[DetailSize * DetailSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32((byte)(grass[i] * 255f), (byte)(dirt[i] * 255f), (byte)(rock[i] * 255f), 255);
            }
            return SaveTexture(DetailPath, pixels, DetailSize, TextureWrapMode.Repeat, TextureImporterFormat.Automatic, TextureImporterFormat.ASTC_6x6);
        }

        private static float[] LoadDetail(string path)
        {
            var source = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            RenderTexture target = RenderTexture.GetTemporary(DetailSize, DetailSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            var copy = new Texture2D(DetailSize, DetailSize, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, DetailSize, DetailSize), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);

            float[] values = copy.GetPixels().Select(c => c.grayscale).ToArray();
            Object.DestroyImmediate(copy);
            float mean = values.Average();
            float deviation = Mathf.Sqrt(values.Average(v => (v - mean) * (v - mean)));
            return values.Select(v => Mathf.Clamp01(0.5f + (v - mean) / (deviation * 5f))).ToArray();
        }

        internal static Texture2D SaveTexture(string path, Color32[] pixels, int size, TextureWrapMode wrap, TextureImporterFormat standalone, TextureImporterFormat android)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = wrap;
            importer.maxTextureSize = size;
            SetPlatform(importer, "Standalone", size, standalone);
            SetPlatform(importer, "Android", size, android);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void SetPlatform(TextureImporter importer, string platform, int size, TextureImporterFormat format)
        {
            TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
            settings.overridden = true;
            settings.maxTextureSize = size;
            settings.format = format;
            importer.SetPlatformTextureSettings(settings);
        }

        internal static Texture2D LoadPixels(string path)
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(path));
            return texture;
        }

        /// <summary>Giữ lại các thông số đã chỉnh tay trên material, chỉ gắn lại texture và vùng phủ của mask.</summary>
        private static Material CreateMaterial(Shader shader, Texture2D detail, Texture2D mask, Vector2 maskMin)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.shader = shader;
            material.SetTexture("_DetailMap", detail);
            material.SetTexture("_RoadMask", mask);
            material.SetVector("_MaskRect", new Vector4(maskMin.x, maskMin.y, 1f / GroundMask.WorldSize, 1f / GroundMask.WorldSize));
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }
    }
}
