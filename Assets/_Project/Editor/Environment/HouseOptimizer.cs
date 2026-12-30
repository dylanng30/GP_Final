using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game.Editor.Environment
{
    /// <summary>
    /// Gộp các mảnh của mỗi nhà trong làng thành một mesh có LOD và bóng tối ở góc khuất, dùng chung một material.
    /// Mảnh gốc vẫn bật để giữ collider, chỉ tắt MeshRenderer. Chạy lại sau khi thêm nhà hoặc sửa model.
    /// Menu: Tools > Elementia > Houses > Optimize | Restore Original.
    /// </summary>
    public static class HouseOptimizer
    {
        internal const string CombinedName = "Combined_Render";

        private const string BuildingsPath = "ELEMENTIA_MAP/Zone_02_Village/Buildings";
        private const string HouseFolder = "Assets/_Project/02_Art/3D/Environment/Houses";
        private const string OutputFolder = HouseFolder + "/Optimized";
        private const string MaterialPath = OutputFolder + "/M_House_Palette.mat";
        private const string PaletteMaterialName = "M_Palette_GradientGrid";
        private const string ShaderName = "Game/Environment/PaletteLit";

        // Mặt trống được trang trí riêng nên không gộp.
        private static readonly string[] SeparateParts = { "LT_Trong" };

        // Nhìn từ xa thì bỏ các khối rời nhỏ hơn chừng này (m). Bộ rút gọn tự động của Unity làm mất cả tường và mái.
        private const float FarDetailSize = 2f;

        // Nhà nhỏ thì ngưỡng trên giảm theo, tính bằng tỉ lệ đường chéo của nhà.
        private const float FarDetailRatio = 0.1f;

        // Mesh đổ bóng chỉ giữ các khối dài hơn chừng này so với đường chéo nhà, đủ để mái che tường và hero.
        private const float ShadowDetailRatio = 0.5f;

        // Nhà thấp hơn tỉ lệ màn hình này thì chuyển sang mesh xa, khoảng 35 m ở mức Low và 60 m ở mức Medium.
        private const float FarScreenHeight = 0.15f;

        private const int SkyDirectionCount = 96;
        private const int DepthMapSize = 2048;

        // Mặt úp xuống không nhận hướng trời nào, coi như khuất một nửa.
        private const float DownwardOcclusion = 0.5f;

        private struct Part
        {
            public Mesh mesh;
            public Matrix4x4 toHouse;
        }

        [MenuItem("Tools/Elementia/Houses/Optimize")]
        public static void Optimize()
        {
            if (!TryFindBuildings(out Transform buildings)) return;

            if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder(HouseFolder, Path.GetFileName(OutputFolder));
            Material material = ShareMaterial();
            var meshes = new Dictionary<string, (Mesh near, Mesh far, Mesh shadow)>();
            int houseCount = 0, partCount = 0;
            using (var baker = new ShadeBaker())
            {
                foreach (Transform house in buildings)
                {
                    MeshRenderer[] parts = Parts(house);
                    if (!house.gameObject.activeInHierarchy || parts.Length < 2) continue;

                    string key = parts[0].GetComponent<MeshFilter>().sharedMesh.name.Split('_')[0] + "_" + parts.Length;
                    if (!meshes.TryGetValue(key, out var mesh))
                    {
                        Mesh near = CreateMesh(house, parts, baker);
                        Mesh far = CreateFarMesh(near, Mathf.Min(FarDetailSize / house.lossyScale.x, near.bounds.size.magnitude * FarDetailRatio));
                        Mesh shadow = CreateFarMesh(near, near.bounds.size.magnitude * ShadowDetailRatio);
                        mesh = (SaveMesh($"{OutputFolder}/{key}_Near.asset", near), SaveMesh($"{OutputFolder}/{key}_Far.asset", far),
                            SaveMesh($"{OutputFolder}/{key}_Shadow.asset", shadow));
                        meshes.Add(key, mesh);
                    }
                    Attach(house, parts, mesh, material);
                    houseCount++;
                    partCount += parts.Length;
                }
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(buildings.gameObject.scene);
            Debug.Log($"[Houses] Đã gộp {partCount} mảnh của {houseCount} nhà thành {houseCount} renderer, dùng {meshes.Count} mesh:\n"
                + string.Join("\n", meshes.Select(m => $"  {m.Key}: {m.Value.near.GetIndexCount(0) / 3} | {m.Value.far.GetIndexCount(0) / 3} | bóng {m.Value.shadow.GetIndexCount(0) / 3} tam giác")));
        }

        [MenuItem("Tools/Elementia/Houses/Restore Original")]
        public static void RestoreOriginal()
        {
            if (!TryFindBuildings(out Transform buildings)) return;

            foreach (Transform house in buildings)
            {
                Transform combined = house.Find(CombinedName);
                if (combined == null) continue;

                foreach (MeshRenderer part in Parts(house)) SetEnabled(part, true);
                Object.DestroyImmediate(combined.gameObject);
            }
            EditorSceneManager.MarkSceneDirty(buildings.gameObject.scene);
        }

        private static bool TryFindBuildings(out Transform buildings)
        {
            GameObject found = GameObject.Find(BuildingsPath);
            buildings = found != null ? found.transform : null;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Houses] Hãy thoát Play Mode trước.");
                return false;
            }
            if (buildings == null) Debug.LogError($"[Houses] Scene đang mở không có {BuildingsPath}.");
            return buildings != null;
        }

        /// <summary>Các mảnh dùng bảng màu chung của nhà. Đồ trang trí thêm vào với material khác được để nguyên.</summary>
        private static MeshRenderer[] Parts(Transform house) =>
            house.GetComponentsInChildren<MeshRenderer>()
                .Where(r => !IsGenerated(r.transform) && !SeparateParts.Contains(r.name) && r.TryGetComponent(out MeshFilter filter)
                    && filter.sharedMesh != null && AssetDatabase.GetAssetPath(filter.sharedMesh).StartsWith(HouseFolder)
                    && r.sharedMaterials.Length == 1)
                .ToArray();

        private static bool IsGenerated(Transform item) => item.name == CombinedName || (item.parent != null && item.parent.name == CombinedName);

        /// <summary>Năm model nhà đang mang năm bản sao của cùng một material. Trỏ tất cả về một material.</summary>
        private static Material ShareMaterial()
        {
            string[] models = AssetDatabase.FindAssets("t:Model", new[] { HouseFolder }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                Texture palette = models.SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<GameObject>()
                    .Select(go => go.GetComponent<MeshRenderer>()).First(r => r != null && r.sharedMaterial != null).sharedMaterial.mainTexture;
                material = new Material(Shader.Find(ShaderName)) { enableInstancing = true };
                material.SetTexture("_BaseMap", palette);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            var identifier = new AssetImporter.SourceAssetIdentifier(typeof(Material), PaletteMaterialName);
            foreach (string model in models)
            {
                AssetImporter importer = AssetImporter.GetAtPath(model);
                if (importer.GetExternalObjectMap().TryGetValue(identifier, out Object current) && current == material) continue;

                importer.AddRemap(identifier, material);
                importer.SaveAndReimport();
            }
            return material;
        }

        private static Mesh CreateMesh(Transform house, MeshRenderer[] renderers, ShadeBaker baker)
        {
            Part[] parts = renderers.Select(r => new Part
            {
                mesh = r.GetComponent<MeshFilter>().sharedMesh,
                toHouse = house.worldToLocalMatrix * r.transform.localToWorldMatrix,
            }).ToArray();

            var mesh = new Mesh { name = house.name };
            mesh.CombineMeshes(parts.Select(p => new CombineInstance { mesh = p.mesh, transform = p.toHouse }).ToArray(), true, true, false);
            mesh.uv2 = null;
            mesh.tangents = null;
            mesh.colors32 = BakeOcclusion(mesh, house.lossyScale.x, baker);
            mesh.RecalculateBounds();
            mesh.Optimize();
            return mesh;
        }

        /// <summary>Tách mesh thành các khối liền nhau rồi chỉ giữ những khối đủ lớn để còn thấy được từ xa.</summary>
        private static Mesh CreateFarMesh(Mesh source, float minSize)
        {
            Vector3[] vertices = source.vertices;
            int[] triangles = source.triangles;

            // Đỉnh bị tách ở cạnh cứng, nên khối được nối theo vị trí chứ không theo chỉ số đỉnh.
            var points = new Dictionary<Vector3Int, int>();
            var pointOf = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3Int key = Vector3Int.RoundToInt(vertices[i] * 1000f);
                if (!points.TryGetValue(key, out pointOf[i])) points.Add(key, pointOf[i] = points.Count);
            }
            int[] parent = Enumerable.Range(0, points.Count).ToArray();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int root = Find(pointOf[triangles[i]]);
                parent[Find(pointOf[triangles[i + 1]])] = root;
                parent[Find(pointOf[triangles[i + 2]])] = Find(root);
            }

            var bounds = new Dictionary<int, Bounds>();
            foreach (int vertex in triangles)
            {
                int root = Find(pointOf[vertex]);
                if (!bounds.TryGetValue(root, out Bounds box)) box = new Bounds(vertices[vertex], Vector3.zero);
                box.Encapsulate(vertices[vertex]);
                bounds[root] = box;
            }

            Vector3[] normals = source.normals;
            Vector2[] uv = source.uv;
            Color32[] colors = source.colors32;
            var remap = new Dictionary<int, int>();
            var kept = new List<int>();
            var farTriangles = new List<int>();
            foreach (int vertex in triangles)
            {
                if (bounds[Find(pointOf[vertex])].size.magnitude < minSize) continue;

                if (!remap.TryGetValue(vertex, out int index))
                {
                    index = kept.Count;
                    remap.Add(vertex, index);
                    kept.Add(vertex);
                }
                farTriangles.Add(index);
            }
            var mesh = new Mesh();
            mesh.SetVertices(kept.Select(i => vertices[i]).ToArray());
            mesh.SetNormals(kept.Select(i => normals[i]).ToArray());
            mesh.SetUVs(0, kept.Select(i => uv[i]).ToArray());
            mesh.SetColors(kept.Select(i => colors[i]).ToArray());
            mesh.SetTriangles(farTriangles, 0);
            mesh.RecalculateBounds();
            mesh.Optimize();
            return mesh;

            int Find(int point)
            {
                while (parent[point] != point) point = parent[point] = parent[parent[point]];
                return point;
            }
        }

        /// <summary>Bóng tối theo đỉnh, chỉ tính vật chắn là chính ngôi nhà nên các nhà cùng loại dùng chung được.</summary>
        private static Color32[] BakeOcclusion(Mesh mesh, float scale, ShadeBaker baker)
        {
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            int[] triangles = mesh.triangles;

            // Lấy mẫu hơi lùi vào trong tam giác và nhấc khỏi mặt, để đỉnh nằm ở khe giữa hai khối không bị đen hẳn.
            int size = Mathf.CeilToInt(Mathf.Sqrt(triangles.Length));
            var positions = new Color[size * size];
            var directions = new Color[size * size];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 center = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                for (int k = 0; k < 3; k++)
                {
                    int vertex = triangles[i + k];
                    Vector3 point = (Vector3.Lerp(vertices[vertex], center, 0.12f) + normals[vertex] * 0.04f) * scale;
                    positions[i + k] = new Color(point.x, point.y, point.z, 1f);
                    directions[i + k] = new Color(normals[vertex].x, normals[vertex].y, normals[vertex].z, 1f);
                }
            }

            Bounds bounds = mesh.bounds;
            bounds = new Bounds(bounds.center * scale, bounds.size * scale);
            var casters = new List<ShadeBaker.Caster> { new ShadeBaker.Caster { mesh = mesh, matrix = Matrix4x4.Scale(Vector3.one * scale) } };
            Texture2D positionMap = CreatePointMap(positions, size), normalMap = CreatePointMap(directions, size);
            float[] visibility = baker.Bake(positionMap, normalMap, ShadeBaker.SkyDirections(SkyDirectionCount), casters, bounds,
                DepthMapSize, 0.03f, 0f, true, DownwardOcclusion);
            Object.DestroyImmediate(positionMap);
            Object.DestroyImmediate(normalMap);

            var sums = new float[vertices.Length];
            var counts = new int[vertices.Length];
            for (int i = 0; i < triangles.Length; i++)
            {
                sums[triangles[i]] += visibility[i];
                counts[triangles[i]]++;
            }
            return sums.Select((sum, i) =>
            {
                byte value = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(counts[i] > 0 ? sum / counts[i] : 1f));
                return new Color32(value, value, value, 255);
            }).ToArray();
        }

        private static Texture2D CreatePointMap(Color[] values, int size)
        {
            var map = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point };
            map.SetPixels(values);
            map.Apply(false);
            return map;
        }

        /// <summary>Ghi đè lên file cũ nếu có, để các nhà đang dùng mesh không mất tham chiếu.</summary>
        private static Mesh SaveMesh(string path, Mesh mesh)
        {
            mesh.name = Path.GetFileNameWithoutExtension(path);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            return MeshAssets.Overwrite(existing, mesh);
        }

        private static void Attach(Transform house, MeshRenderer[] parts, (Mesh near, Mesh far, Mesh shadow) mesh, Material material)
        {
            Transform combined = Child(house, CombinedName);
            // Bản đầu tiên của tool gắn renderer thẳng lên object này.
            if (combined.TryGetComponent(out MeshRenderer oldRenderer)) Object.DestroyImmediate(oldRenderer);
            if (combined.TryGetComponent(out MeshFilter oldFilter)) Object.DestroyImmediate(oldFilter);

            if (!combined.TryGetComponent(out LODGroup group)) group = combined.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[]
            {
                new LOD(FarScreenHeight, new Renderer[] { CreateRenderer(combined, "Near", mesh.near, material) }),
                new LOD(0.005f, new Renderer[] { CreateRenderer(combined, "Far", mesh.far, material) }),
            });
            group.RecalculateBounds();
            CreateRenderer(combined, "Shadow", mesh.shadow, material).shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            foreach (MeshRenderer part in parts) SetEnabled(part, false);
        }

        private static MeshRenderer CreateRenderer(Transform parent, string name, Mesh mesh, Material material)
        {
            Transform child = Child(parent, name);
            if (!child.TryGetComponent(out MeshFilter filter)) filter = child.gameObject.AddComponent<MeshFilter>();
            if (!child.TryGetComponent(out MeshRenderer renderer)) renderer = child.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            GameObjectUtility.SetStaticEditorFlags(child.gameObject, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return renderer;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;

            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.gameObject.layer = parent.gameObject.layer;
            return child;
        }

        private static void SetEnabled(MeshRenderer renderer, bool enabled)
        {
            renderer.enabled = enabled;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
    }
}
