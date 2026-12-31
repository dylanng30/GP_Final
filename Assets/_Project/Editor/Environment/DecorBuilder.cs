using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game.Editor.Environment
{
    /// <summary>
    /// Thay mộc nhân, chum vại, lò rèn, đe, giếng, bảng thông báo và các loại đèn bằng model dùng bảng màu chung với nhà.
    /// Object cũ vẫn giữ vị trí và collider, chỉ tắt hiển thị; model mới nằm trong object con. Chạy lại sau khi sửa model.
    /// Menu: Tools > Elementia > Decor > Build | Restore Original.
    /// </summary>
    public static class DecorBuilder
    {
        private const string MapRootName = "ELEMENTIA_MAP";
        private const string ModelFolder = "Assets/_Project/02_Art/3D/Environment/Decor";
        private const string ModelPath = ModelFolder + "/Decor.fbx";
        private const string MaterialPath = ModelFolder + "/M_Decor.mat";
        private const string HouseMaterialPath = "Assets/_Project/02_Art/3D/Environment/Houses/Optimized/M_House_Palette.mat";
        private const string RenderName = "Decor_Render";
        private const string FarName = "Far";
        private const string FarSuffix = "_Far";

        // Khoảng cách ở LOD Bias 1 (m): đổi sang bản rút gọn, và ngừng vẽ (cộng thêm theo kích thước) như đồ trang trí khác.
        private const float FarDistance = 28f;
        private const float CullBaseDistance = 35f;
        private const float CullDistancePerMeter = 10f;

        /// <summary>Tên object trong scene và tên mesh thay thế.</summary>
        private static readonly Dictionary<string, string> Replacements = new Dictionary<string, string>
        {
            { "TrainingDummy_0", "TrainingDummy_A" },
            { "TrainingDummy_1", "TrainingDummy_B" },
            { "TrainingDummy_2", "TrainingDummy_C" },
            { "a pot1", "Pot_1" },
            { "a pot2", "Pot_2" },
            { "a pot3", "Pot_3" },
            { "a pot4", "Pot_4" },
            { "a pot5", "Pot_5" },
            { "a pot6", "Pot_6" },
            { "Forge", "Forge" },
            { "Anvil", "Anvil" },
            { "Well_Village", "Well" },
            { "NoticeBoard (Quests)", "NoticeBoard" },
            { "lamp", "LampPost" },
        };

        // Đèn đá mỗi khu một tên, nên nhận theo mesh cũ.
        private const string OldLanternMesh = "StoneLantern";
        private const string LanternMesh = "StoneLantern";

        [MenuItem("Tools/Elementia/Decor/Build")]
        public static void Build()
        {
            if (!TryFindTargets(out List<Transform> targets)) return;

            Dictionary<string, Mesh> meshes = LoadMeshes();
            Material material = PrepareMaterial();
            if (meshes.Count == 0 || material == null) return;

            int near = 0, far = 0;
            foreach (Transform target in targets)
            {
                string meshName = ReplacementOf(target);
                MeshRenderer[] originals = Originals(target);
                Transform holder = Child(target, RenderName, target.gameObject);
                // Vật nằm trong vùng đã bake bóng thì vật cũ đã tắt bóng thời gian thực, bản mới theo đúng thiết lập đó.
                ShadowCastingMode shadows = originals.Length > 0 ? originals[0].shadowCastingMode : ShadowCastingMode.Off;
                MeshRenderer nearRenderer = SetMesh(holder, meshes[meshName], material, shadows);
                MeshRenderer farRenderer = null;
                if (meshes.TryGetValue(meshName + FarSuffix, out Mesh farMesh)) farRenderer = SetMesh(Child(holder, FarName, target.gameObject), farMesh, material, shadows);
                SetLods(holder, nearRenderer, farRenderer);
                foreach (MeshRenderer original in originals) original.enabled = false;
                near += Triangles(meshes[meshName]);
                far += Triangles(farMesh != null ? farMesh : meshes[meshName]);
            }

            EditorSceneManager.MarkSceneDirty(targets[0].gameObject.scene);
            Debug.Log($"[Decor] Đã thay {targets.Count} vật: {near} tam giác khi ở gần, {far} khi ở xa.");
        }

        [MenuItem("Tools/Elementia/Decor/Restore Original")]
        public static void RestoreOriginal()
        {
            if (!TryFindTargets(out List<Transform> targets)) return;

            foreach (Transform target in targets)
            {
                Transform holder = target.Find(RenderName);
                if (holder == null) continue;

                foreach (MeshRenderer original in Originals(target)) original.enabled = true;
                Object.DestroyImmediate(holder.gameObject);
            }
            EditorSceneManager.MarkSceneDirty(targets[0].gameObject.scene);
        }

        private static bool TryFindTargets(out List<Transform> targets)
        {
            targets = new List<Transform>();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Decor] Hãy thoát Play Mode trước.");
                return false;
            }
            GameObject map = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(go => go.name == MapRootName);
            if (map != null) targets = map.GetComponentsInChildren<Transform>(true).Where(t => ReplacementOf(t) != null).ToList();
            if (targets.Count == 0) Debug.LogError($"[Decor] Scene đang mở không có {MapRootName} hoặc không có vật nào cần thay.");
            return targets.Count > 0;
        }

        private static string ReplacementOf(Transform target)
        {
            if (target.name == RenderName || target.name == FarName) return null;
            if (Replacements.TryGetValue(target.name, out string mesh)) return mesh;
            return target.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null && filter.sharedMesh.name == OldLanternMesh ? LanternMesh : null;
        }

        private static MeshRenderer[] Originals(Transform target)
        {
            Transform holder = target.Find(RenderName);
            return target.GetComponentsInChildren<MeshRenderer>(true).Where(r => holder == null || !r.transform.IsChildOf(holder)).ToArray();
        }

        private static Dictionary<string, Mesh> LoadMeshes()
        {
            if (!(AssetImporter.GetAtPath(ModelPath) is ModelImporter importer))
            {
                Debug.LogError($"[Decor] Không tìm thấy {ModelPath}.");
                return new Dictionary<string, Mesh>();
            }
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.importAnimation)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.None;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().ToDictionary(m => m.name);
        }

        private static Material PrepareMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) return material;

            var house = AssetDatabase.LoadAssetAtPath<Material>(HouseMaterialPath);
            if (house == null)
            {
                Debug.LogError("[Decor] Thiếu material nhà. Hãy chạy Houses > Optimize trước.");
                return null;
            }
            material = new Material(house);
            material.SetFloat("_Cull", (float)CullMode.Back);
            material.SetFloat("_OcclusionStrength", 0.8f);
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }

        private static Transform Child(Transform parent, string name, GameObject source)
        {
            Transform child = parent.Find(name);
            if (child == null)
            {
                child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                child.SetParent(parent, false);
            }
            child.gameObject.layer = source.layer;
            GameObjectUtility.SetStaticEditorFlags(child.gameObject, GameObjectUtility.GetStaticEditorFlags(source));
            return child;
        }

        private static MeshRenderer SetMesh(Transform target, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            target.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = target.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows;
            return renderer;
        }

        private static void SetLods(Transform holder, Renderer near, Renderer far)
        {
            if (!holder.TryGetComponent(out LODGroup group)) group = holder.gameObject.AddComponent<LODGroup>();
            Renderer last = far != null ? far : near;
            group.SetLODs(far != null ? new[] { new LOD(0.5f, new[] { near }), new LOD(0.01f, new[] { far }) } : new[] { new LOD(0.01f, new[] { near }) });
            group.RecalculateBounds();
            float size = group.size * Mathf.Abs(holder.lossyScale.x);
            var cull = new LOD(ScreenHeight(size, CullBaseDistance + near.bounds.size.magnitude * CullDistancePerMeter), new[] { last });
            group.SetLODs(far != null ? new[] { new LOD(ScreenHeight(size, FarDistance), new[] { near }), cull } : new[] { cull });
        }

        private static float ScreenHeight(float size, float distance) =>
            Mathf.Clamp(size / (2f * distance * Mathf.Tan(30f * Mathf.Deg2Rad)), 0.005f, 0.95f);

        private static int Triangles(Mesh mesh) => (int)mesh.GetIndexCount(0) / 3;
    }
}
