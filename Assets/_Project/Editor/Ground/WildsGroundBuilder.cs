using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Editor.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor.Ground
{
    /// <summary>
    /// Dựng mặt đất hiển thị cho các đảo ngoài làng: dải đảo nối, đảo núi lửa, đảo boss và ba đảo nhỏ.
    /// Cùng cách làm với <see cref="GroundBuilder"/>: hàn đỉnh, tô đường vào mask, bake bóng. Màu đất chuyển dần từ cỏ sang tro.
    /// Object gốc vẫn bật để giữ collider và dữ liệu tìm đường, chỉ tắt MeshRenderer.
    /// Menu: Tools > Elementia > Ground > Wilds > Build | Bake Shadows | Place Border Bridge | Restore Original.
    /// </summary>
    public static class WildsGroundBuilder
    {
        private const string GroundName = "Ground_Wilds";
        private const string OldRenderName = "Islands_Render";
        private const string MaterialPath = "Assets/_Project/02_Art/3D/Environment/Ground/M_Ground_Wilds.mat";
        private const float ChunkSize = 64f;
        private const float FarDistance = 85f;
        private const int FarLod = 2;
        private const float FillerMargin = 3f, FillerSink = 0.35f;

        // Đảo núi lửa rộng hơn đảo làng nên mask phủ rộng hơn một chút (m).
        private const float WorldSize = 272f;
        private const int Supersample = 2;
        private const float RoadBlurRadius = 0.45f;
        private const float ScorchRadius = 2.4f;

        // Mặt nghiêng hơn mức này là vách đá: giữ góc cạnh và màu gốc.
        private const float CliffSlope = 0.55f;
        private const int ColorSmoothing = 2;

        // Màu đất đổi từ cỏ sang tro trong khoảng z này, đường đổi từ cát sang đất cháy ngay trước đảo núi lửa.
        private const float GrassEnd = 27f, AshStart = -15f;
        private const float SandRoadEnd = -12f, DarkRoadStart = -40f;

        private const string BridgePath = "Assets/_Project/02_Art/3D/Environment/Bridge/Bridge_VolcanoBorder.fbx";
        private const string BridgeName = "Bridge_VolcanoBorder";

        // Hai đầu mặt cầu, khớp với độ cao collider của Path_Connecting và Path_Volcano_Main.
        private static readonly Vector3 BridgeStart = new Vector3(2.28f, 0.17f, -21.65f), BridgeEnd = new Vector3(2.72f, 0.245f, -30.65f);

        private static readonly string[] VolcanicNames = { "Island_Volcano", "Island_BossArena", "Islet_SouthWest" };
        private static readonly string[] GreenNames =
            { "Island_Strip_A", "Island_Strip_B", "Island_Strip_C", "Island_Strip_D", "Island_Strip_E", "Islet_West", "Islet_East" };
        private static readonly string[] RoadPrefixes = { "Path_Connecting", "Path_Volcano_" };
        private static readonly string[] LavaPrefixes = { "Lava_River", "LavaPool", "Arena_LavaMoat" };

        // Alpha: 1 là cỏ, 0 là đất đá.
        private static readonly Color Grass = new Color(0.34f, 0.69f, 0.225f, 1f);
        private static readonly Color DryGrass = new Color(0.5f, 0.6f, 0.29f, 1f);
        private static readonly Color Dust = new Color(0.45f, 0.4f, 0.31f, 0.25f);

        private sealed class Island
        {
            public MeshRenderer renderer;
            public MeshCollider collider;
            public Vector3[] positions;
            public Vector3[] normals;
            public Color[] colors;
            public int[] triangles;

            // Pháp tuyến và màu chỉ tính từ mặt đi được, dùng ở chỗ hai đảo nối nhau.
            public Vector3[] topNormals;
            public Color[] topColors;
        }

        public static bool IsActive(Transform terrain)
        {
            Transform holder = terrain != null ? terrain.Find(GroundName) : null;
            return holder != null && holder.gameObject.activeSelf;
        }

        [MenuItem("Tools/Elementia/Ground/Wilds/Build")]
        public static void Build()
        {
            if (!GroundBuilder.TryFindTerrain(out Transform terrain)) return;

            Shader shader = Shader.Find(GroundBuilder.ShaderName);
            var detail = AssetDatabase.LoadAssetAtPath<Texture2D>(GroundBuilder.DetailPath);
            if (shader == null || detail == null)
            {
                Debug.LogError("[Wilds] Cần chạy Tools > Elementia > Ground > Build cho đảo làng trước.");
                return;
            }

            Physics.SyncTransforms();
            Island[] volcanic = VolcanicNames.Select(n => LoadIsland(terrain.Find(n), null)).ToArray();
            Color ash = AshColor(volcanic[0]);
            foreach (Island island in volcanic) MuteColors(island, ash);
            Island[] islands = volcanic.Concat(GreenNames.Select(n => LoadIsland(terrain.Find(n), ash))).ToArray();
            JoinIslands(islands);
            foreach (Island island in islands)
            {
                for (int i = 0; i < ColorSmoothing; i++) SmoothColors(island);
            }
            MeshRenderer[] roads = Roads(terrain).ToArray();

            Bounds area = islands[0].renderer.bounds;
            foreach (Island island in islands) area.Encapsulate(island.renderer.bounds);
            if (Mathf.Max(area.size.x, area.size.z) > WorldSize) Debug.LogWarning($"[Wilds] Các đảo rộng {area.size}, vượt vùng phủ {WorldSize} m của mask.");
            var maskMin = new Vector2(area.center.x - WorldSize * 0.5f, area.center.z - WorldSize * 0.5f);

            string folder = terrain.gameObject.scene.path.Replace(".unity", "");
            Color32[] pixels = Rasterize(roads, LavaSurfaces(terrain.parent), islands, maskMin);
            GroundMask.CopyShade(GroundMask.Load(MaskPath(folder)), pixels);
            Material material = CreateMaterial(shader, detail, SaveMask(folder, pixels), maskMin);

            Transform holder = terrain.Find(GroundName);
            if (holder == null)
            {
                holder = new GameObject(GroundName).transform;
                holder.SetParent(terrain, false);
            }
            holder.gameObject.SetActive(true);
            (int count, int near, int far) = SaveChunks(folder + "/WildsChunks.asset", islands, holder, material);

            SetOriginalVisible(terrain, false);
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            Debug.Log($"[Wilds] Đã dựng {count} ô đất, {near} tam giác (ở xa {far}, gốc {islands.Sum(i => i.triangles.Length) / 3}), gộp {roads.Length} con đường.");
        }

        [MenuItem("Tools/Elementia/Ground/Wilds/Restore Original")]
        public static void RestoreOriginal()
        {
            if (!GroundBuilder.TryFindTerrain(out Transform terrain)) return;

            Transform holder = terrain.Find(GroundName);
            if (holder != null) holder.gameObject.SetActive(false);
            SetOriginalVisible(terrain, true);
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        }

        /// <summary>Bake bóng nắng và bóng chân của núi, đá, công trình lên đất. Không đổi gì trên các vật đó.</summary>
        [MenuItem("Tools/Elementia/Ground/Wilds/Bake Shadows")]
        public static void BakeShadows()
        {
            if (!GroundBuilder.TryFindTerrain(out Transform terrain)) return;

            string folder = terrain.gameObject.scene.path.Replace(".unity", "");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Color32[] pixels = GroundMask.Load(MaskPath(folder));
            Light sun = RenderSettings.sun;
            if (!IsActive(terrain) || material == null || pixels == null || sun == null)
            {
                Debug.LogError("[Wilds] Cần chạy Wilds > Build trước, và scene phải có Sun Source.");
                return;
            }

            Transform map = terrain.parent, holder = terrain.Find(GroundName), gameplay = map.Find("Gameplay");
            Vector4 rect = material.GetVector("_MaskRect");
            var area = new Bounds(new Vector3(rect.x + WorldSize * 0.5f, 0f, rect.y + WorldSize * 0.5f), new Vector3(WorldSize, 90f, WorldSize));
            var lowerLods = new HashSet<Renderer>(map.GetComponentsInChildren<LODGroup>().SelectMany(g => g.GetLODs().Skip(1)).SelectMany(l => l.renderers));
            MeshRenderer[] surfaces = holder.GetComponentsInChildren<MeshRenderer>().Where(r => !lowerLods.Contains(r)).ToArray();
            List<ShadeBaker.Caster> casters = map.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.enabled && !lowerLods.Contains(r) && r.bounds.Intersects(area) && IsSolid(r)
                    && !(gameplay != null && r.transform.IsChildOf(gameplay)) && !GroundShadowBaker.IsVegetation(r.transform, map))
                .SelectMany(GroundShadowBaker.ToCasters).ToList();

            using (var baker = new ShadeBaker())
            {
                var (positions, normals) = baker.RenderSurface(surfaces.SelectMany(GroundShadowBaker.ToCasters), rect, GroundMask.Size);
                try
                {
                    float[] sunlight = baker.Bake(positions, normals, ShadeBaker.SunDirections(-sun.transform.forward, 16, 1.1f), casters, area, 4096, 0.2f, 0.12f, false, 1f);
                    float[] sky = baker.Bake(positions, normals, ShadeBaker.SkyDirections(48), casters, area, 2048, 0.25f, 0.15f, true, 1f);
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        pixels[i].a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(Mathf.Lerp(1f, sunlight[i], sun.shadowStrength) * Mathf.Lerp(1f, sky[i], 0.8f)));
                    }
                }
                finally
                {
                    Object.DestroyImmediate(positions);
                    Object.DestroyImmediate(normals);
                }
            }
            SaveMask(folder, pixels);
            Debug.Log($"[Wilds] Đã bake bóng tĩnh từ {casters.Count} mảnh vật chắn.");
        }

        /// <summary>Đặt cầu gỗ qua khoảng hở giữa dải đảo nối và đảo núi lửa. Collider của đường vẫn là mặt đi như cũ.</summary>
        [MenuItem("Tools/Elementia/Ground/Wilds/Place Border Bridge")]
        public static void PlaceBridge()
        {
            if (!GroundBuilder.TryFindTerrain(out Transform terrain)) return;

            if (AssetImporter.GetAtPath(BridgePath) is not ModelImporter importer)
            {
                Debug.LogError($"[Wilds] Không có {BridgePath}.");
                return;
            }
            var palette = terrain.Find("Island_Strip_E").GetComponent<MeshRenderer>().sharedMaterial;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.SaveAndReimport();

            Transform zone = terrain.parent.Find("Zone_03_ConnectingPath");
            Transform bridge = zone.Find(BridgeName);
            if (bridge == null)
            {
                bridge = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BridgePath), zone)).transform;
                bridge.name = BridgeName;
                bridge.SetPositionAndRotation((BridgeStart + BridgeEnd) * 0.5f, Quaternion.LookRotation(BridgeEnd - BridgeStart));
                Undo.RegisterCreatedObjectUndo(bridge.gameObject, "Place Border Bridge");
            }
            foreach (MeshRenderer renderer in bridge.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterials = Enumerable.Repeat(palette, renderer.sharedMaterials.Length).ToArray();
                Debug.Log($"[Wilds] Cầu {renderer.bounds.min} -> {renderer.bounds.max}, tỉ lệ {bridge.lossyScale}.");
            }
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        }

        private static string MaskPath(string folder) => folder + "/WildsMask.png";

        private static Texture2D SaveMask(string folder, Color32[] pixels) =>
            GroundBuilder.SaveTexture(MaskPath(folder), pixels, GroundMask.Size, TextureWrapMode.Clamp, TextureImporterFormat.BC7, TextureImporterFormat.ASTC_6x6);

        private static bool IsSolid(Renderer renderer) =>
            renderer.sharedMaterials.All(m => m != null && m.renderQueue < (int)RenderQueue.Transparent);

        private static IEnumerable<MeshRenderer> Roads(Transform terrain) =>
            terrain.Find("Roads").GetComponentsInChildren<MeshRenderer>().Where(r => RoadPrefixes.Any(r.name.StartsWith));

        private static IEnumerable<MeshRenderer> LavaSurfaces(Transform map) =>
            map.GetComponentsInChildren<MeshRenderer>().Where(r => LavaPrefixes.Any(r.name.StartsWith) && !r.name.EndsWith("LavaFall"));

        /// <summary>Đảo gốc đã được TriangleBudget thay bằng Islands_Render, nên khi trả lại thì bật object đó.</summary>
        private static void SetOriginalVisible(Transform terrain, bool visible)
        {
            foreach (MeshRenderer road in Roads(terrain)) road.enabled = visible;
            Transform old = terrain.Find(OldRenderName);
            bool hasOld = old != null && old.childCount > 0;
            if (old != null) old.gameObject.SetActive(visible);
            foreach (string name in VolcanicNames.Concat(GreenNames)) terrain.Find(name).GetComponent<MeshRenderer>().enabled = visible && !hasOld;
        }

        // ---------------- Màu ----------------

        /// <summary>Màu trung bình của mặt đất núi lửa.</summary>
        private static Color AshColor(Island volcano)
        {
            Color sum = Color.clear;
            int count = 0;
            for (int i = 0; i < volcano.positions.Length; i++)
            {
                if (volcano.normals[i].y < 0.8f) continue;
                sum += volcano.colors[i];
                count++;
            }
            sum /= Mathf.Max(1, count);
            sum.a = 0f;
            return sum;
        }

        /// <summary>Kéo các mảng đất đỏ về gần màu tro, để màu nổi nhất vẫn là dung nham.</summary>
        private static void MuteColors(Island island, Color ash)
        {
            for (int i = 0; i < island.colors.Length; i++)
            {
                if (island.normals[i].y > CliffSlope) island.colors[i] = Color.Lerp(island.colors[i], ash, 0.35f);
                island.topColors[i] = Color.Lerp(island.topColors[i], ash, 0.35f);
            }
        }

        /// <summary>Ở chỗ hai đảo chồng lên nhau, bỏ ảnh hưởng của vách khỏi mép trên để không lộ vệt cong.</summary>
        private static void JoinIslands(Island[] islands)
        {
            foreach (Island island in islands)
            {
                for (int i = 0; i < island.positions.Length; i++)
                {
                    if (island.topNormals[i] == Vector3.zero || island.normals[i].y > 0.97f) continue;
                    Vector3 position = island.positions[i];
                    float best = float.MinValue;
                    foreach (Island other in islands)
                    {
                        if (other != island && GroundBuilder.TryGetHeight(position, other.collider, out float height) && Mathf.Abs(height - position.y) < 0.8f) best = Mathf.Max(best, height);
                    }
                    if (best == float.MinValue) continue;

                    // Mép đảo gốc bị hạ xuống một chút, nâng lại cho bằng mặt đảo kia.
                    if (best - position.y < 0.3f) island.positions[i].y = Mathf.Max(position.y, best + 0.01f);
                    island.normals[i] = Vector3.Slerp(island.topNormals[i], Vector3.up, 0.8f);
                    island.colors[i] = island.topColors[i];
                }
            }
        }

        private static Color BiomeColor(Vector3 p, Color ash)
        {
            float noise = Mathf.PerlinNoise(p.x * 0.09f + 31f, p.z * 0.09f + 7f) - 0.5f + 0.5f * (Mathf.PerlinNoise(p.x * 0.27f + 3f, p.z * 0.27f + 19f) - 0.5f);
            float t = Mathf.Clamp01(Mathf.InverseLerp(GrassEnd, AshStart, p.z) + noise * 0.45f);
            Color color = t < 0.4f ? Color.Lerp(Grass, DryGrass, Mathf.SmoothStep(0f, 1f, t / 0.4f))
                : t < 0.68f ? Color.Lerp(DryGrass, Dust, Mathf.SmoothStep(0f, 1f, (t - 0.4f) / 0.28f))
                : Color.Lerp(Dust, ash, Mathf.SmoothStep(0f, 1f, (t - 0.68f) / 0.3f));
            float patch = 1f + 0.14f * (Mathf.PerlinNoise(p.x * 0.16f + 71f, p.z * 0.16f + 43f) - 0.5f);
            return new Color(color.r * patch, color.g * patch, color.b * patch, color.a);
        }

        // ---------------- Mesh ----------------

        /// <param name="ash">Khác null thì tô lại mặt đất theo dải màu cỏ, đất khô, tro. Null thì giữ màu gốc.</param>
        private static Island LoadIsland(Transform source, Color? ash)
        {
            Mesh mesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = source.GetComponent<MeshRenderer>();
            Material original = renderer.sharedMaterial;
            Texture2D palette = GroundBuilder.LoadPixels(AssetDatabase.GetAssetPath(original.GetTexture("_BaseMap")));
            Color tint = original.HasProperty("_BaseColor") ? original.GetColor("_BaseColor") : Color.white;
            Vector3[] raw = mesh.vertices;
            Vector2[] uv = mesh.uv;
            int[] rawTriangles = mesh.triangles;

            var indices = new Dictionary<Vector3Int, int>();
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var weights = new List<float>();
            var topNormals = new List<Vector3>();
            var topColors = new List<Color>();
            var topWeights = new List<float>();
            var triangles = new int[rawTriangles.Length];
            for (int i = 0; i < rawTriangles.Length; i += 3)
            {
                Vector3 a = source.TransformPoint(raw[rawTriangles[i]]);
                Vector3 b = source.TransformPoint(raw[rawTriangles[i + 1]]);
                Vector3 c = source.TransformPoint(raw[rawTriangles[i + 2]]);
                Vector3 cross = Vector3.Cross(b - a, c - a);
                float area = Mathf.Max(cross.magnitude, 1e-5f);
                Vector2 center = (uv[rawTriangles[i]] + uv[rawTriangles[i + 1]] + uv[rawTriangles[i + 2]]) / 3f;
                Color color = palette.GetPixelBilinear(center.x, center.y) * tint;
                bool isGreen = color.g > color.r && color.g > color.b * 1.15f;
                bool isTop = cross.normalized.y > CliffSlope;
                color.a = 0f;

                for (int k = 0; k < 3; k++)
                {
                    Vector3 position = k == 0 ? a : k == 1 ? b : c;
                    Color vertexColor = color;
                    if (ash.HasValue && (isTop || isGreen))
                    {
                        vertexColor = BiomeColor(position, ash.Value);
                        if (!isTop) vertexColor = Color.Lerp(vertexColor, new Color(0.25f, 0.2f, 0.14f, vertexColor.a), 0.35f);
                    }
                    Vector3Int key = Vector3Int.RoundToInt(position * 200f);
                    if (!indices.TryGetValue(key, out int index))
                    {
                        index = positions.Count;
                        indices.Add(key, index);
                        positions.Add(position);
                        normals.Add(Vector3.zero);
                        colors.Add(Color.clear);
                        weights.Add(0f);
                        topNormals.Add(Vector3.zero);
                        topColors.Add(Color.clear);
                        topWeights.Add(0f);
                    }
                    if (isTop)
                    {
                        topNormals[index] += cross;
                        topColors[index] += vertexColor * area;
                        topWeights[index] += area;
                    }
                    normals[index] += cross;
                    colors[index] += vertexColor * area;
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
                topNormals = topNormals.Select(n => n.normalized).ToArray(),
                topColors = topColors.Select((c, i) => topWeights[i] > 0f ? c / topWeights[i] : Color.clear).ToArray(),
            };
        }

        /// <summary>Hòa màu với các đỉnh lân cận để ranh giới giữa các mảng đất không gãy theo tam giác. Vách đá giữ nguyên.</summary>
        private static void SmoothColors(Island island)
        {
            var sums = new Color[island.colors.Length];
            var counts = new int[island.colors.Length];
            for (int i = 0; i < island.triangles.Length; i += 3)
            {
                for (int k = 0; k < 3; k++)
                {
                    int from = island.triangles[i + k], to = island.triangles[i + (k + 1) % 3];
                    if (island.normals[from].y < 0.75f || island.normals[to].y < 0.75f) continue;
                    sums[from] += island.colors[to];
                    sums[to] += island.colors[from];
                    counts[from]++;
                    counts[to]++;
                }
            }
            for (int i = 0; i < sums.Length; i++)
            {
                if (counts[i] > 0) island.colors[i] = Color.Lerp(island.colors[i], sums[i] / counts[i], 0.5f);
            }
        }

        private static (int count, int near, int far) SaveChunks(string path, Island[] islands, Transform holder, Material material)
        {
            // Gộp các đảo vào một mesh để bản rút gọn của các ô vẫn khớp mép nhau.
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            foreach (Island island in islands)
            {
                int offset = positions.Count;
                bool[] hidden = island.positions.Select(p => islands.Any(o => o != island && GroundBuilder.IsBelow(p, o.collider))).ToArray();
                for (int t = 0; t < island.triangles.Length; t += 3)
                {
                    int a = island.triangles[t], b = island.triangles[t + 1], c = island.triangles[t + 2];
                    Vector3 pa = island.positions[a], pb = island.positions[b], pc = island.positions[c];
                    if (GroundBuilder.IsBelowFog(pa, pb, pc)) continue;
                    if (hidden[a] && hidden[b] && hidden[c])
                    {
                        if (Vector3.Cross(pb - pa, pc - pa).normalized.y > 0.5f) continue;
                        if (islands.Any(o => o != island && GroundBuilder.IsBuried(pa, o.collider))) continue;
                    }
                    triangles.Add(offset + a);
                    triangles.Add(offset + b);
                    triangles.Add(offset + c);
                }
                positions.AddRange(island.positions);
                normals.AddRange(island.normals);
                colors.AddRange(island.colors);
            }

            var whole = new Mesh { indexFormat = IndexFormat.UInt32 };
            whole.SetVertices(positions);
            whole.SetNormals(normals);
            whole.SetColors(colors);
            whole.SetTriangles(triangles, 0);
            MeshLodUtility.GenerateMeshLods(whole, 4);
            int[] reduced = whole.GetIndices(0, Mathf.Min(FarLod, whole.lodCount - 1), true);
            Object.DestroyImmediate(whole);

            Dictionary<string, Mesh> saved = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(m => m.name);
            string fileName = Path.GetFileNameWithoutExtension(path);
            // Unity đặt tên object chính theo tên file, nên dùng một mesh rỗng giữ vai trò đó.
            if (!saved.Remove(fileName)) AssetDatabase.CreateAsset(new Mesh { name = fileName }, path);

            var used = new HashSet<string>();
            Dictionary<(int x, int z), List<int>> nearGroups = Group(triangles), farGroups = Group(reduced);
            foreach (var group in nearGroups)
            {
                string name = $"{GroundName}_{group.Key.x}_{group.Key.z}";
                Mesh near = Save(CreateMesh(name, group.Value));
                Mesh far = farGroups.TryGetValue(group.Key, out List<int> list) ? Save(CreateMesh(name + "_Far", list, Filler(group.Key))) : null;
                AttachChunk(holder, name, near, far, material);
            }
            foreach (Transform stale in holder.Cast<Transform>().Where(t => !used.Contains(t.name)).ToArray()) Object.DestroyImmediate(stale.gameObject);
            foreach (Mesh stale in saved.Values.Where(m => !used.Contains(m.name)).ToArray()) Object.DestroyImmediate(stale, true);
            AssetDatabase.SaveAssets();
            return (nearGroups.Count, triangles.Count / 3, reduced.Length / 3);

            Mesh Save(Mesh mesh)
            {
                used.Add(mesh.name);
                if (saved.TryGetValue(mesh.name, out Mesh existing)) return MeshAssets.Overwrite(existing, mesh);
                AssetDatabase.AddObjectToAsset(mesh, path);
                return mesh;
            }

            Dictionary<(int x, int z), List<int>> Group(IReadOnlyList<int> source)
            {
                var groups = new Dictionary<(int x, int z), List<int>>();
                for (int i = 0; i < source.Count; i += 3)
                {
                    Vector3 center = (positions[source[i]] + positions[source[i + 1]] + positions[source[i + 2]]) / 3f;
                    var key = (Mathf.FloorToInt(center.x / ChunkSize), Mathf.FloorToInt(center.z / ChunkSize));
                    if (!groups.TryGetValue(key, out List<int> list)) groups.Add(key, list = new List<int>());
                    list.Add(source[i]);
                    list.Add(source[i + 1]);
                    list.Add(source[i + 2]);
                }
                return groups;
            }

            // Ô xa kèm thêm một viền tam giác của ô bên cạnh để che khe hở khi ô bên cạnh đang dùng bản chi tiết.
            List<int> Filler((int x, int z) key)
            {
                var min = new Vector2(key.x * ChunkSize - FillerMargin, key.z * ChunkSize - FillerMargin);
                var max = new Vector2((key.x + 1) * ChunkSize + FillerMargin, (key.z + 1) * ChunkSize + FillerMargin);
                var result = new List<int>();
                foreach (var other in farGroups)
                {
                    if (other.Key == key || Mathf.Abs(other.Key.x - key.x) > 1 || Mathf.Abs(other.Key.z - key.z) > 1) continue;
                    for (int i = 0; i < other.Value.Count; i += 3)
                    {
                        Vector3 a = positions[other.Value[i]], b = positions[other.Value[i + 1]], c = positions[other.Value[i + 2]];
                        if (Mathf.Max(a.x, b.x, c.x) < min.x || Mathf.Min(a.x, b.x, c.x) > max.x) continue;
                        if (Mathf.Max(a.z, b.z, c.z) < min.y || Mathf.Min(a.z, b.z, c.z) > max.y) continue;
                        result.AddRange(other.Value.GetRange(i, 3));
                    }
                }
                return result;
            }

            // Mặt đi được dùng chung đỉnh nên mượt, vách đá tách đỉnh để còn góc cạnh.
            Mesh CreateMesh(string name, List<int> source, List<int> filler = null)
            {
                var remap = new Dictionary<int, int>();
                var p = new List<Vector3>();
                var n = new List<Vector3>();
                var c = new List<Color32>();
                var result = new List<int>(source.Count);
                for (int i = 0; i < source.Count; i += 3)
                {
                    Vector3 face = Vector3.Cross(positions[source[i + 1]] - positions[source[i]], positions[source[i + 2]] - positions[source[i]]).normalized;
                    bool isCliff = face.y < CliffSlope;
                    for (int k = 0; k < 3; k++)
                    {
                        int vertex = source[i + k];
                        if (isCliff || !remap.TryGetValue(vertex, out int index))
                        {
                            index = p.Count;
                            if (!isCliff) remap.Add(vertex, index);
                            p.Add(positions[vertex]);
                            n.Add(isCliff ? Vector3.Slerp(normals[vertex], face, GroundBuilder.RockFacet) : normals[vertex]);
                            c.Add(colors[vertex]);
                        }
                        result.Add(index);
                    }
                }
                // Đỉnh chung với ô này giữ nguyên độ cao nên viền liền mặt, đỉnh phía ngoài hạ xuống dưới mặt của ô bên cạnh.
                var own = new HashSet<int>(source);
                var border = new Dictionary<int, int>();
                foreach (int vertex in filler ?? new List<int>())
                {
                    if (!border.TryGetValue(vertex, out int index))
                    {
                        index = p.Count;
                        border.Add(vertex, index);
                        p.Add(own.Contains(vertex) ? positions[vertex] : positions[vertex] + Vector3.down * FillerSink);
                        n.Add(normals[vertex]);
                        c.Add(colors[vertex]);
                    }
                    result.Add(index);
                }
                var mesh = new Mesh { name = name };
                mesh.SetVertices(p);
                mesh.SetNormals(n);
                mesh.SetColors(c);
                mesh.SetTriangles(result, 0);
                mesh.RecalculateBounds();
                MeshUtility.Optimize(mesh);
                return mesh;
            }
        }

        private static void AttachChunk(Transform holder, string name, Mesh near, Mesh far, Material material)
        {
            Transform chunk = Child(holder, name);
            MeshRenderer nearRenderer = Setup(chunk, near);
            if (far == null) return;

            MeshRenderer farRenderer = Setup(Child(chunk, "Far"), far);
            if (!chunk.TryGetComponent(out LODGroup group)) group = chunk.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.9f, new Renderer[] { nearRenderer }), new LOD(0.001f, new Renderer[] { farRenderer }) });
            group.RecalculateBounds();
            float height = Mathf.Clamp(group.size / (2f * FarDistance * Mathf.Tan(30f * Mathf.Deg2Rad)), 0.01f, 0.99f);
            group.SetLODs(new[] { new LOD(height, new Renderer[] { nearRenderer }), new LOD(0.001f, new Renderer[] { farRenderer }) });

            Transform Child(Transform parent, string childName)
            {
                Transform child = parent.Find(childName);
                if (child != null) return child;
                child = new GameObject(childName, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                child.SetParent(parent, false);
                return child;
            }

            MeshRenderer Setup(Transform target, Mesh mesh)
            {
                target.gameObject.layer = LayerMask.NameToLayer("Ground");
                target.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = target.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return renderer;
            }
        }

        // ---------------- Mask ----------------

        /// <summary>R: đường. G: đất cháy quanh dung nham. B: độ tối của đường. A: bóng tĩnh, bake sau.</summary>
        private static Color32[] Rasterize(MeshRenderer[] roads, IEnumerable<MeshRenderer> lava, Island[] islands, Vector2 min)
        {
            const int size = GroundMask.Size * Supersample;
            const float pixelsPerMeter = size / WorldSize;
            float[] road = Blur(Fill(roads, true), RoadBlurRadius);
            float[] scorch = Blur(Fill(lava, false), ScorchRadius);

            var pixels = new Color32[GroundMask.Size * GroundMask.Size];
            for (int y = 0; y < GroundMask.Size; y++)
            {
                float z = min.y + (y + 0.5f) * WorldSize / GroundMask.Size;
                byte dark = (byte)Mathf.RoundToInt(255f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SandRoadEnd, DarkRoadStart, z)));
                for (int x = 0; x < GroundMask.Size; x++)
                {
                    float roadValue = Mathf.Clamp01(Average(road, x, y));
                    float scorchValue = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.45f, Average(scorch, x, y)));
                    pixels[y * GroundMask.Size + x] = new Color32((byte)Mathf.RoundToInt(255f * roadValue), (byte)Mathf.RoundToInt(255f * scorchValue), dark, 255);
                }
            }
            return pixels;

            float[] Fill(IEnumerable<MeshRenderer> renderers, bool onGroundOnly)
            {
                var coverage = new float[size * size];
                foreach (MeshRenderer renderer in renderers)
                {
                    Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    Vector3[] world = mesh.vertices.Select(renderer.transform.TransformPoint).ToArray();
                    int[] triangles = mesh.triangles;
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        Vector3 a = world[triangles[i]], b = world[triangles[i + 1]], c = world[triangles[i + 2]];
                        if (onGroundOnly)
                        {
                            Vector3 center = (a + b + c) / 3f;
                            float ground = float.MinValue;
                            foreach (Island island in islands)
                            {
                                if (GroundBuilder.TryGetHeight(center, island.collider, out float height)) ground = Mathf.Max(ground, height);
                            }
                            if (Mathf.Abs(ground - center.y) > GroundBuilder.MaxRoadGap) continue;
                        }
                        GroundBuilder.FillTriangle(coverage, size, ToPixel(a), ToPixel(b), ToPixel(c));
                    }
                }
                return coverage;
            }

            float[] Blur(float[] values, float meters)
            {
                int radius = Mathf.Max(1, Mathf.RoundToInt(meters * pixelsPerMeter / 2f));
                for (int i = 0; i < 3; i++) values = GroundBuilder.BoxBlur(GroundBuilder.BoxBlur(values, size, radius, 1, size), size, radius, size, 1);
                return values;
            }

            float Average(float[] values, int x, int y)
            {
                float sum = 0f;
                for (int dy = 0; dy < Supersample; dy++)
                {
                    for (int dx = 0; dx < Supersample; dx++) sum += values[(y * Supersample + dy) * size + x * Supersample + dx];
                }
                return sum / (Supersample * Supersample);
            }

            Vector2 ToPixel(Vector3 p) => (new Vector2(p.x, p.z) - min) * pixelsPerMeter;
        }

        /// <summary>Lần đầu chép thông số từ material đất làng cho đồng bộ. Các lần sau giữ những gì đã chỉnh tay.</summary>
        private static Material CreateMaterial(Shader shader, Texture2D detail, Texture2D mask, Vector2 maskMin)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                var village = AssetDatabase.LoadAssetAtPath<Material>(GroundBuilder.MaterialPath);
                material = village != null ? new Material(village) : new Material(shader);
                material.SetFloat("_RockStrength", 0.5f);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.shader = shader;
            material.SetFloat("_Wilds", 1f);
            material.EnableKeyword("_WILDS");
            material.SetTexture("_DetailMap", detail);
            material.SetTexture("_RoadMask", mask);
            material.SetVector("_MaskRect", new Vector4(maskMin.x, maskMin.y, 1f / WorldSize, 1f / WorldSize));
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }
    }
}
