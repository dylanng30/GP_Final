using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Editor.Ground;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game.Editor.Environment
{
    /// <summary>
    /// Giữ số tam giác mỗi khung hình trong ngân sách: hero và quái dùng LOD, đáy đảo bị sương che thì bỏ, vật nhỏ ở xa không vẽ,
    /// vật tĩnh đã có bóng bake thì thôi đổ bóng thời gian thực. Chạy lại sau khi thêm hero, quái hoặc đồ trang trí.
    /// Menu: Tools > Elementia > Budget > Apply.
    /// </summary>
    public static class TriangleBudget
    {
        private const string MapRootName = "ELEMENTIA_MAP";
        private const string HeroFolder = "Assets/_Project/03_Prefabs/Hero";
        private const string MonsterFolder = "Assets/_Project/03_Prefabs/Monster";
        private const string MountainPath = "Zone_04_VolcanicArea/Mountains_New";
        private const string IslandChunksName = "Islands_Render";
        private const string OldVolcanoChunksName = "Volcano_Render";
        private const int MaxImportedLod = 4;
        private const float ChunkSize = 64f;

        // Đảo nhỏ hơn chừng này (m) để nguyên một mesh, chia ô chỉ tốn thêm lần gọi vẽ.
        private const float MinChunkedIsland = 130f;

        // Ô đảo ở xa hơn chừng này (m, ở LOD Bias 1) dùng bản rút gọn.
        private const float FarIslandDistance = 85f;
        private const int FarIslandLod = 2;

        // Núi tự chọn LOD theo khoảng cách, cộng thêm chừng này mức vì sương đã che bớt chi tiết.
        private const float MountainLodBias = 1f;

        // Quái nặng hơn chừng này tam giác thì dùng LOD 1 ngay cả khi ở gần.
        private const int HeavyMonster = 8000;

        // Khoảng cách ngừng vẽ của vật trang trí ở LOD Bias 1: gốc cộng thêm theo kích thước (m).
        private const float ClutterBaseDistance = 35f;
        private const float ClutterDistancePerMeter = 10f;
        private const float MergedPlantsDistance = 75f;
        private const float MaxClutterSize = 14f;

        /// <summary>LOD dùng khi chơi. Mặt của hero giữ LOD 1 để không mất nét mắt, phần còn lại hạ thêm một mức.</summary>
        private static readonly Dictionary<string, (int level, string[] detailed)> HeroLods = new Dictionary<string, (int, string[])>
        {
            { "Hero_Fire_000", (2, new[] { "CHIBI_Retopo_Head_1" }) },
            { "Hero_Water_000", (2, new[] { "mesh", "mesh.001" }) },
            { "Hero_Mental_000", (2, new string[0]) },
            { "Hero_Earth_000", (1, new string[0]) },
            { "Hero_Wood_000", (1, new string[0]) },
        };

        private static readonly string[] MergedPlantNames = { "WaterPlants", "Undergrowth" };

        // Các mảng nền phải luôn vẽ, dù nhỏ.
        private static readonly string[] StructureNames =
            { "Island", "Islet", "Ground_", "Path_", "Paving", "Paved", "Floor", "Lake", "Stream", "Water", "Lava", "Gate", "Bridge", "Balustrade", "Mountain", "Crag", "Massif", "Mt_" };

        [MenuItem("Tools/Elementia/Budget/Apply")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Budget] Hãy thoát Play Mode trước.");
                return;
            }
            GameObject root = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(go => go.name == MapRootName);
            if (root == null)
            {
                Debug.LogError($"[Budget] Scene đang mở không có {MapRootName}.");
                return;
            }

            Transform map = root.transform;
            string report = ApplyCharacters() + ApplyMountains(map) + ApplyIslands(map) + ApplyClutter(map) + ApplyStaticShadows(map);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[Budget] Đã áp dụng.\n" + report);
        }

        // ---------------- Nhân vật ----------------

        private static string ApplyCharacters()
        {
            string report = "";
            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { HeroFolder, MonsterFolder }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any()) continue;

                foreach (Mesh mesh in prefab.GetComponentsInChildren<Renderer>(true).Select(MeshOf).Where(m => m != null && !m.name.EndsWith("_Shadow")).Distinct().ToArray()) EnableLods(mesh);

                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Renderer[] parts = contents.GetComponentsInChildren<Renderer>(true).Where(r => MeshOf(r) != null && !ShadowProxyBuilder.IsProxy(r)).ToArray();
                    int before = parts.Sum(r => Triangles(MeshOf(r), 0));
                    int level = before > HeavyMonster ? 1 : -1;
                    string[] detailed = { };
                    if (HeroLods.TryGetValue(prefab.name, out var hero)) (level, detailed) = hero;

                    int after = 0;
                    foreach (Renderer part in parts)
                    {
                        Mesh mesh = MeshOf(part);
                        int lod = level < 0 ? -1 : Mathf.Min(detailed.Contains(part.name) ? 1 : level, mesh.lodCount - 1);
                        SetForcedLod(part, lod);
                        after += Triangles(mesh, Mathf.Max(lod, 0));
                    }
                    int shadow = level > 0 ? ShadowProxyBuilder.Build(contents, prefab.name) : after;
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    report += $"  {prefab.name}: {before} -> {after} tam giác, bóng {shadow}\n";
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
            return report;
        }

        private static void SetForcedLod(Renderer renderer, int lod)
        {
            if (renderer is SkinnedMeshRenderer skinned) skinned.forceMeshLod = (short)lod;
            else if (renderer is MeshRenderer mesh) mesh.forceMeshLod = (short)lod;
        }

        /// <summary>Mesh nhập từ model thì bật trong importer, mesh sinh bằng tool thì tạo LOD ngay trên file.</summary>
        private static void EnableLods(Mesh mesh)
        {
            string path = AssetDatabase.GetAssetPath(mesh);
            if (AssetImporter.GetAtPath(path) is ModelImporter importer)
            {
                if (importer.generateMeshLods) return;

                importer.generateMeshLods = true;
                importer.maximumMeshLod = MaxImportedLod;
                importer.SaveAndReimport();
            }
            else if (path.EndsWith(".asset") && mesh.lodCount <= 1 && Triangles(mesh, 0) > 2000)
            {
                MeshLodUtility.GenerateMeshLods(mesh, MaxImportedLod);
                EditorUtility.SetDirty(mesh);
            }
        }

        // ---------------- Map ----------------

        private static string ApplyMountains(Transform map)
        {
            Transform mountains = map.Find(MountainPath);
            if (mountains == null) return "";

            MeshRenderer[] renderers = mountains.GetComponentsInChildren<MeshRenderer>();
            foreach (Mesh mesh in renderers.Select(MeshOf).Distinct().ToArray()) EnableLods(mesh);
            foreach (MeshRenderer renderer in renderers)
            {
                // Mesh bị gộp tĩnh thì không đổi LOD theo khoảng cách được.
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                renderer.meshLodSelectionBias = MountainLodBias;
            }
            return $"  Núi: {renderers.Length} khối tự đổi LOD theo khoảng cách\n";
        }

        /// <summary>
        /// Dựng mesh hiển thị cho các đảo ngoài đảo làng: bỏ phần đáy đã bị sương che, và chia ô đảo lớn để chỉ vẽ phần trong khung hình.
        /// Mesh gốc chỉ tắt hiển thị, vẫn giữ collider.
        /// </summary>
        private static string ApplyIslands(Transform map)
        {
            Transform terrain = map.Find("Terrain");
            // Đảo núi lửa và dải đảo nối đã có mặt đất riêng, tự chia ô và rút gọn.
            if (WildsGroundBuilder.IsActive(terrain)) return "  Các đảo ngoài làng: đang dùng mặt đất của Ground > Wilds\n";

            MeshRenderer[] islands = terrain.Cast<Transform>()
                .Where(t => (t.name.StartsWith("Island_") || t.name.StartsWith("Islet_")) && !GroundBuilder.IslandNames.Contains(t.name))
                .Select(t => t.GetComponent<MeshRenderer>()).Where(r => r != null).ToArray();

            Transform old = terrain.Find(OldVolcanoChunksName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform holder = terrain.Find(IslandChunksName);
            if (holder == null)
            {
                holder = new GameObject(IslandChunksName).transform;
                holder.SetParent(terrain, false);
            }

            string path = map.gameObject.scene.path.Replace(".unity", "") + "/IslandChunks.asset";
            Dictionary<string, Mesh> saved = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(m => m.name);
            string fileName = Path.GetFileNameWithoutExtension(path);
            // Unity đặt tên object chính theo tên file, nên dùng một mesh rỗng giữ vai trò đó.
            if (!saved.Remove(fileName)) AssetDatabase.CreateAsset(new Mesh { name = fileName }, path);

            int before = 0, after = 0;
            var used = new HashSet<string>();
            foreach (MeshRenderer island in islands)
            {
                Mesh source = MeshOf(island);
                Vector3[] vertices = source.vertices.Select(island.transform.TransformPoint).ToArray();
                Vector3[] normals = source.normals.Select(island.transform.TransformDirection).ToArray();
                Vector2[] uv = source.uv;
                int[] triangles = source.triangles;
                Vector3 size = island.bounds.size;
                bool isChunked = Mathf.Max(size.x, size.z) > MinChunkedIsland;
                var groups = new SortedDictionary<(int x, int z), List<int>>();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                    if (GroundBuilder.IsBelowFog(a, b, c)) continue;

                    Vector3 center = (a + b + c) / 3f;
                    var key = isChunked ? (Mathf.FloorToInt(center.x / ChunkSize), Mathf.FloorToInt(center.z / ChunkSize)) : (0, 0);
                    if (!groups.TryGetValue(key, out List<int> list)) groups.Add(key, list = new List<int>());
                    list.Add(triangles[i]);
                    list.Add(triangles[i + 1]);
                    list.Add(triangles[i + 2]);
                }

                Dictionary<(int x, int z), Mesh> farMeshes = isChunked ? CreateFarChunks(vertices, uv, triangles) : new Dictionary<(int x, int z), Mesh>();
                foreach (var group in groups)
                {
                    var mesh = new Mesh { name = $"{island.name}_{group.Key.x}_{group.Key.z}" };
                    mesh.SetVertices(group.Value.Select(v => vertices[v]).ToArray());
                    mesh.SetNormals(group.Value.Select(v => normals[v]).ToArray());
                    mesh.SetUVs(0, group.Value.Select(v => uv[v]).ToArray());
                    mesh.SetTriangles(Enumerable.Range(0, group.Value.Count).ToArray(), 0);
                    mesh.RecalculateBounds();
                    after += group.Value.Count / 3;
                    mesh = Save(mesh);
                    Mesh far = farMeshes.TryGetValue(group.Key, out Mesh created) ? created : null;
                    if (far != null)
                    {
                        far.name = mesh.name + "_Far";
                        far = Save(far);
                    }
                    AttachChunk(holder, island, mesh, far);
                }
                before += triangles.Length / 3;
                island.enabled = false;
            }

            Mesh Save(Mesh mesh)
            {
                used.Add(mesh.name);
                if (saved.TryGetValue(mesh.name, out Mesh existing)) return MeshAssets.Overwrite(existing, mesh);

                AssetDatabase.AddObjectToAsset(mesh, path);
                return mesh;
            }

            foreach (Transform stale in holder.Cast<Transform>().Where(t => !used.Contains(t.name)).ToArray()) Object.DestroyImmediate(stale.gameObject);
            foreach (Mesh stale in saved.Values.Where(m => !used.Contains(m.name))) Object.DestroyImmediate(stale, true);
            return $"  Các đảo ngoài làng: {before} -> {after} tam giác, {holder.childCount} ô\n";
        }

        private static void AttachChunk(Transform holder, MeshRenderer island, Mesh mesh, Mesh far)
        {
            Transform chunk = holder.Find(mesh.name);
            if (chunk == null)
            {
                chunk = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                chunk.SetParent(holder, false);
            }
            chunk.gameObject.layer = island.gameObject.layer;
            MeshRenderer near = SetMesh(chunk, mesh);
            if (far == null) return;

            Transform child = chunk.Find("Far");
            if (child == null)
            {
                child = new GameObject("Far", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                child.SetParent(chunk, false);
            }
            child.gameObject.layer = chunk.gameObject.layer;
            MeshRenderer distant = SetMesh(child, far);
            if (!chunk.TryGetComponent(out LODGroup group)) group = chunk.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.9f, new Renderer[] { near }), new LOD(0.001f, new Renderer[] { distant }) });
            group.RecalculateBounds();
            float height = Mathf.Clamp(group.size / (2f * FarIslandDistance * Mathf.Tan(30f * Mathf.Deg2Rad)), 0.01f, 0.99f);
            group.SetLODs(new[] { new LOD(height, new Renderer[] { near }), new LOD(0.001f, new Renderer[] { distant }) });

            MeshRenderer SetMesh(Transform target, Mesh shared)
            {
                target.GetComponent<MeshFilter>().sharedMesh = shared;
                var renderer = target.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = island.sharedMaterials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                return renderer;
            }
        }

        /// <summary>
        /// Bản rút gọn của cả đảo rồi mới chia ô, để mép các ô vẫn khớp nhau.
        /// Hàn đỉnh theo vị trí và màu, nên ranh giới giữa các mảng màu được giữ lại.
        /// </summary>
        private static Dictionary<(int x, int z), Mesh> CreateFarChunks(Vector3[] vertices, Vector2[] uv, int[] triangles)
        {
            var remap = new Dictionary<(Vector3Int, Vector2Int), int>();
            var positions = new List<Vector3>();
            var colors = new List<Vector2>();
            var welded = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                if (GroundBuilder.IsBelowFog(vertices[triangles[i]], vertices[triangles[i + 1]], vertices[triangles[i + 2]])) continue;

                for (int k = 0; k < 3; k++)
                {
                    int vertex = triangles[i + k];
                    var key = (Vector3Int.RoundToInt(vertices[vertex] * 200f), Vector2Int.RoundToInt(uv[vertex] * 64f));
                    if (!remap.TryGetValue(key, out int index))
                    {
                        index = positions.Count;
                        remap.Add(key, index);
                        positions.Add(vertices[vertex]);
                        colors.Add(uv[vertex]);
                    }
                    welded.Add(index);
                }
            }

            var whole = new Mesh { indexFormat = IndexFormat.UInt32 };
            whole.SetVertices(positions);
            whole.SetUVs(0, colors);
            whole.SetTriangles(welded, 0);
            whole.RecalculateNormals();
            MeshLodUtility.GenerateMeshLods(whole, MaxImportedLod);
            int[] reduced = whole.GetIndices(0, Mathf.Min(FarIslandLod, whole.lodCount - 1), true);
            Vector3[] normals = whole.normals;
            Object.DestroyImmediate(whole);

            var groups = new Dictionary<(int x, int z), List<int>>();
            for (int i = 0; i < reduced.Length; i += 3)
            {
                Vector3 center = (positions[reduced[i]] + positions[reduced[i + 1]] + positions[reduced[i + 2]]) / 3f;
                var key = (Mathf.FloorToInt(center.x / ChunkSize), Mathf.FloorToInt(center.z / ChunkSize));
                if (!groups.TryGetValue(key, out List<int> list)) groups.Add(key, list = new List<int>());
                list.AddRange(new[] { reduced[i], reduced[i + 1], reduced[i + 2] });
            }
            return groups.ToDictionary(g => g.Key, g =>
            {
                var mesh = new Mesh();
                int[] used = g.Value.Distinct().ToArray();
                Dictionary<int, int> local = used.Select((v, i) => (v, i)).ToDictionary(p => p.v, p => p.i);
                mesh.SetVertices(used.Select(v => positions[v]).ToArray());
                mesh.SetNormals(used.Select(v => normals[v]).ToArray());
                mesh.SetUVs(0, used.Select(v => colors[v]).ToArray());
                mesh.SetTriangles(g.Value.Select(v => local[v]).ToArray(), 0);
                mesh.RecalculateBounds();
                return mesh;
            });
        }

        /// <summary>Gắn LODGroup một mức cho vật trang trí để ngừng vẽ khi ở xa.</summary>
        private static string ApplyClutter(Transform map)
        {
            int count = 0;
            foreach (MeshRenderer renderer in map.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || MeshOf(renderer) == null) continue;

                bool isOurs = renderer.TryGetComponent(out LODGroup group) && group.lodCount == 1;
                if (!isOurs && renderer.GetComponentInParent<LODGroup>() != null) continue;

                float size = renderer.bounds.size.magnitude;
                bool isPlants = MergedPlantNames.Any(renderer.name.Contains);
                if (!isPlants && (size > MaxClutterSize || StructureNames.Any(n => renderer.name.Contains(n) || renderer.transform.parent.name.Contains(n)))) continue;

                if (!isOurs) group = renderer.gameObject.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(0.5f, new Renderer[] { renderer }) });
                group.RecalculateBounds();
                float distance = isPlants ? MergedPlantsDistance : ClutterBaseDistance + size * ClutterDistancePerMeter;
                float worldSize = group.size * MaxAbs(group.transform.lossyScale);
                float height = Mathf.Clamp(worldSize / (2f * distance * Mathf.Tan(30f * Mathf.Deg2Rad)), 0.005f, 0.95f);
                group.SetLODs(new[] { new LOD(height, new Renderer[] { renderer }) });
                count++;
            }
            return $"  Vật trang trí: {count} vật ngừng vẽ khi ở xa\n";
        }

        /// <summary>Trong vùng đã bake bóng lên đất, chỉ nhà còn cần bóng thời gian thực để mái che được tường và hero.</summary>
        private static string ApplyStaticShadows(Transform map)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(GroundBuilder.MaterialPath);
            if (material == null) return "";

            Vector4 rect = material.GetVector("_MaskRect");
            var area = new Rect(rect.x, rect.y, GroundMask.WorldSize, GroundMask.WorldSize);
            Transform buildings = map.Find("Zone_02_Village/Buildings");
            Transform ground = map.Find("Terrain/" + GroundBuilder.GroundName);
            float south = ground.GetComponentsInChildren<MeshRenderer>().Min(g => g.bounds.min.z);
            int count = 0;
            foreach (MeshRenderer renderer in map.GetComponentsInChildren<MeshRenderer>())
            {
                Vector3 center = renderer.bounds.center;
                if (renderer.shadowCastingMode == ShadowCastingMode.Off || !area.Contains(new Vector2(center.x, center.z))) continue;
                if (renderer.transform.IsChildOf(buildings) || center.z < south) continue;

                renderer.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                count++;
            }
            return $"  Tắt bóng thời gian thực của {count} vật đã có bóng bake\n";
        }

        private static Mesh MeshOf(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            return renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
        }

        private static int Triangles(Mesh mesh, int lod) =>
            Enumerable.Range(0, mesh.subMeshCount).Sum(s => (int)mesh.GetLod(s, Mathf.Min(lod, mesh.lodCount - 1)).indexCount / 3);

        private static float MaxAbs(Vector3 v) => Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
