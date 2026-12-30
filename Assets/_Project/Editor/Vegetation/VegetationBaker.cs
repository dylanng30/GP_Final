using System;
using System.Collections.Generic;
using System.Linq;
using Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor.Vegetation
{
    /// <summary>
    /// Gom cỏ, bụi, hoa đặt tay trong map vào một file dữ liệu để <see cref="VegetationRenderer"/> vẽ theo ô.
    /// Object gốc vẫn nằm trong scene nhưng bị ẩn và gắn tag EditorOnly, nên không vào bản build.
    /// Menu: Tools > Elementia > Vegetation > Edit Sources (hiện object gốc để sửa) | Bake (gom lại và ẩn đi).
    /// </summary>
    public static class VegetationBaker
    {
        private const string MapRootName = "ELEMENTIA_MAP";
        private const string RendererName = "Vegetation_Instanced";
        private const string DataName = "Vegetation.asset";
        private const string SourceTag = "EditorOnly";
        private const float CellSize = 16f;

        // Nền nhà cao hơn mặt đất ít nhất chừng này thì cỏ bên dưới bị bỏ.
        private const float FloorClearance = 0.1f;

        private static readonly string[] DensityRoots = { "Grass_Density", "Bush_Density" };
        private static readonly string[] FlowerPrefixes = { "Flower01", "Flowers01" };
        private static readonly string[] FloorSuffixes = { "_ThemDa", "_BeDa", "_DeDa" };

        private struct Source
        {
            public LODGroup group;
            public int tier;
        }

        [MenuItem("Tools/Elementia/Vegetation/Bake")]
        public static void Bake()
        {
            if (!TryFindMap(out Transform map)) return;

            List<Source> sources = CollectSources(map);
            if (sources.Count == 0)
            {
                Debug.LogError("[Vegetation] Không tìm thấy cỏ, bụi, hoa nào trong map.");
                return;
            }

            int total = sources.Count;
            Physics.SyncTransforms();
            Collider[] floors = map.GetComponentsInChildren<MeshCollider>()
                .Where(c => FloorSuffixes.Any(c.name.EndsWith)).ToArray<Collider>();
            sources.RemoveAll(s => IsUnderFloor(s.group.transform.position, floors));

            VegetationData data = SaveData(map.gameObject.scene, sources);
            SetSourcesVisible(map, false);

            Transform holder = map.Find(RendererName);
            if (holder == null)
            {
                holder = new GameObject(RendererName).transform;
                holder.SetParent(map, false);
            }
            if (!holder.TryGetComponent(out VegetationRenderer renderer)) renderer = holder.gameObject.AddComponent<VegetationRenderer>();
            var serialized = new SerializedObject(renderer);
            serialized.FindProperty("data").objectReferenceValue = data;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            holder.gameObject.SetActive(true);
            renderer.Rebuild();

            EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
            SceneView.RepaintAll();
            Debug.Log($"[Vegetation] Đã gom {sources.Count} cụm vào {data.cells.Length} ô, bỏ {total - sources.Count} cụm nằm dưới nền nhà.");
        }

        [MenuItem("Tools/Elementia/Vegetation/Edit Sources")]
        public static void EditSources()
        {
            if (!TryFindMap(out Transform map)) return;

            SetSourcesVisible(map, true);
            Transform holder = map.Find(RendererName);
            if (holder != null) holder.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
            Debug.Log("[Vegetation] Đang hiện object gốc. Sửa xong hãy chạy Tools > Elementia > Vegetation > Bake.");
        }

        private static bool TryFindMap(out Transform map)
        {
            map = null;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Vegetation] Hãy thoát Play Mode trước.");
                return false;
            }

            GameObject root = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(go => go.name == MapRootName);
            if (root == null)
            {
                Debug.LogError($"[Vegetation] Scene đang mở không có {MapRootName}.");
                return false;
            }
            map = root.transform;
            return true;
        }

        private static List<Source> CollectSources(Transform map)
        {
            var sources = new List<Source>();
            foreach (string rootName in DensityRoots)
            {
                Transform root = map.Find(rootName);
                if (root == null) continue;

                // Grass_25, Grass_50...: số cuối tên là mức mật độ mà nhóm bắt đầu xuất hiện.
                foreach (Transform tierGroup in root)
                {
                    if (!tierGroup.gameObject.activeSelf) continue;

                    int percent = int.Parse(tierGroup.name.Substring(tierGroup.name.LastIndexOf('_') + 1));
                    int tier = Mathf.Clamp(Mathf.CeilToInt(percent / 25f), 1, VegetationData.TierCount);
                    sources.AddRange(tierGroup.GetComponentsInChildren<LODGroup>(true)
                        .Where(g => IsVisibleBelow(g.transform, tierGroup))
                        .Select(g => new Source { group = g, tier = tier }));
                }
            }

            // Hoa chưa chia nhóm mật độ, nên rải đều vào bốn nấc.
            LODGroup[] flowers = Flowers(map).ToArray();
            for (int i = 0; i < flowers.Length; i++)
            {
                sources.Add(new Source { group = flowers[i], tier = i % VegetationData.TierCount + 1 });
            }
            return sources;
        }

        private static IEnumerable<LODGroup> Flowers(Transform map) =>
            map.GetComponentsInChildren<LODGroup>(true)
                .Where(g => FlowerPrefixes.Any(g.name.StartsWith) && (g.gameObject.activeInHierarchy || g.CompareTag(SourceTag)));

        /// <summary>Cụm bị tắt tay bên trong nhóm thì không gom. Trạng thái ẩn của chính nhóm gốc thì bỏ qua.</summary>
        private static bool IsVisibleBelow(Transform item, Transform root)
        {
            for (Transform t = item; t != root; t = t.parent)
            {
                if (!t.gameObject.activeSelf) return false;
            }
            return true;
        }

        private static bool IsUnderFloor(Vector3 position, Collider[] floors)
        {
            var ray = new Ray(position + Vector3.up * 5f, Vector3.down);
            return floors.Any(f => f.Raycast(ray, out RaycastHit hit, 6f) && hit.point.y > position.y + FloorClearance);
        }

        private static VegetationData SaveData(Scene scene, List<Source> sources)
        {
            var prototypes = new List<VegetationData.Prototype>();
            var prototypeIndices = new Dictionary<string, int>();
            var cells = new SortedDictionary<(int x, int z), List<(int prototype, Source source)>>();
            foreach (Source source in sources)
            {
                VegetationData.Prototype prototype = CreatePrototype(source.group);
                if (!prototypeIndices.TryGetValue(prototype.name, out int index))
                {
                    index = prototypes.Count;
                    prototypeIndices.Add(prototype.name, index);
                    prototypes.Add(prototype);
                }

                Vector3 position = source.group.transform.position;
                var key = (Mathf.FloorToInt(position.x / CellSize), Mathf.FloorToInt(position.z / CellSize));
                if (!cells.TryGetValue(key, out var list)) cells.Add(key, list = new List<(int, Source)>());
                list.Add((index, source));
            }

            string folder = scene.path.Substring(0, scene.path.Length - ".unity".Length);
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(folder).Replace('\\', '/'), System.IO.Path.GetFileName(folder));
            }
            string path = $"{folder}/{DataName}";
            var data = AssetDatabase.LoadAssetAtPath<VegetationData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<VegetationData>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.prototypes = prototypes.ToArray();
            data.cells = cells.Values.Select(items => CreateCell(items, data.prototypes)).ToArray();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            return data;
        }

        private static VegetationData.Prototype CreatePrototype(LODGroup group)
        {
            LOD[] lods = group.GetLODs();
            Renderer[] renderers = lods.Select(l => l.renderers.Single()).ToArray();
            Mesh[] meshes = renderers.Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
            Material material = renderers[0].sharedMaterials.Single();
            if (!material.enableInstancing) throw new InvalidOperationException($"Material {material.name} chưa bật GPU Instancing.");

            return new VegetationData.Prototype
            {
                name = $"{meshes[0].name}/{material.name}",
                material = material,
                lodMeshes = meshes,
                lodScreenHeights = lods.Select(l => l.screenRelativeTransitionHeight).ToArray(),
                size = group.size,
            };
        }

        private static VegetationData.Cell CreateCell(List<(int prototype, Source source)> items, VegetationData.Prototype[] prototypes)
        {
            Bounds? bounds = null;
            var batches = new List<VegetationData.Batch>();
            foreach (var group in items.GroupBy(i => i.prototype).OrderBy(g => g.Key))
            {
                Source[] ordered = group.Select(i => i.source).OrderBy(s => s.tier).ToArray();
                batches.Add(new VegetationData.Batch
                {
                    prototype = group.Key,
                    countPerTier = Enumerable.Range(1, VegetationData.TierCount).Select(t => ordered.Count(s => s.tier <= t)).ToArray(),
                    instances = ordered.Select(s => new VegetationData.Instance
                    {
                        position = s.group.transform.position,
                        rotation = s.group.transform.rotation,
                        scale = s.group.transform.lossyScale.x,
                    }).ToArray(),
                });

                foreach (Source source in ordered)
                {
                    // Cộng thêm một phần kích thước để gió đẩy lá ra ngoài mà không bị cắt.
                    float reach = prototypes[group.Key].size * source.group.transform.lossyScale.x * 1.2f;
                    var box = new Bounds(source.group.transform.position, Vector3.one * (reach * 2f));
                    if (bounds.HasValue)
                    {
                        Bounds merged = bounds.Value;
                        merged.Encapsulate(box);
                        bounds = merged;
                    }
                    else bounds = box;
                }
            }
            return new VegetationData.Cell { bounds = bounds.GetValueOrDefault(), batches = batches.ToArray() };
        }

        private static void SetSourcesVisible(Transform map, bool visible)
        {
            IEnumerable<GameObject> sources = DensityRoots.Select(map.Find).Where(t => t != null).Select(t => t.gameObject)
                .Concat(Flowers(map).Select(g => g.gameObject)).ToArray();
            foreach (GameObject source in sources)
            {
                source.tag = SourceTag;
                source.SetActive(visible);
            }
        }
    }
}
