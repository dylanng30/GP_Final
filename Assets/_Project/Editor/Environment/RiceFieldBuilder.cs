using System.Linq;
using Game.Editor.Ground;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor.Environment
{
    /// <summary>
    /// Thay ruộng lúa và bù nhìn của làng bằng model dùng bảng màu chung với nhà. Giữ nguyên object, vị trí và tên cũ.
    /// Ruộng có ba giai đoạn (mạ, lúa xanh, lúa chín) và bản rút gọn khi ở xa. Chạy lại sau khi sửa model.
    /// Menu: Tools > Elementia > Fields > Build | Restore Original.
    /// </summary>
    public static class RiceFieldBuilder
    {
        private const string FieldsPath = "ELEMENTIA_MAP/Zone_02_Village/RiceFields";
        private const string ModelFolder = "Assets/_Project/02_Art/3D/Environment/Field";
        private const string FieldModel = ModelFolder + "/RiceField.fbx";
        private const string ScarecrowModel = ModelFolder + "/Scarecrow.fbx";
        private const string MaterialPath = ModelFolder + "/M_RiceField.mat";
        private const string HouseMaterialPath = "Assets/_Project/02_Art/3D/Environment/Houses/Optimized/M_House_Palette.mat";
        private const string OldFolder = "Assets/_Project/02_Art/3D/Environment/Generated";
        private const string FarName = "Far";

        // Xa hơn chừng này (m, ở LOD Bias 1) dùng bản rút gọn, rồi ngừng vẽ.
        private const float FarDistance = 32f;
        private const float CullDistance = 125f;

        private enum Stage { Ripe, Green, Seedling }

        /// <summary>Giai đoạn của từng ruộng theo số thứ tự trong tên. Ruộng đánh dấu xoay thì quay 180 độ cho đỡ lặp.</summary>
        private static readonly (Stage stage, bool isTurned)[] Fields =
        {
            (Stage.Ripe, false), (Stage.Ripe, true), (Stage.Green, false), (Stage.Seedling, true),
            (Stage.Ripe, true), (Stage.Green, true), (Stage.Ripe, false),
            (Stage.Green, false), (Stage.Seedling, false), (Stage.Green, true),
        };

        // Theo số thứ tự của Scarecrow_0, Scarecrow_1.
        private static readonly string[] Scarecrows = { "Scarecrow_B", "Scarecrow_A" };

        [MenuItem("Tools/Elementia/Fields/Build")]
        public static void Build()
        {
            if (!TryFindFields(out Transform root)) return;

            Mesh[] fieldMeshes = LoadMeshes(FieldModel), scarecrowMeshes = LoadMeshes(ScarecrowModel);
            Material material = PrepareMaterial();
            if (fieldMeshes.Length == 0 || scarecrowMeshes.Length == 0 || material == null) return;

            int near = 0, far = 0;
            for (int i = 0; i < Fields.Length; i++)
            {
                Transform field = root.Find("RiceField_" + i);
                if (field == null) continue;

                string meshName = "RiceField_" + Fields[i].stage;
                Mesh nearMesh = fieldMeshes.First(m => m.name == meshName), farMesh = fieldMeshes.First(m => m.name == meshName + "_Far");
                field.localRotation = Quaternion.Euler(0f, Fields[i].isTurned ? 180f : 0f, 0f);
                MeshRenderer nearRenderer = SetMesh(field, nearMesh, material);
                MeshRenderer farRenderer = SetMesh(FarChild(field), farMesh, material);
                SetLods(field, nearRenderer, farRenderer);
                near += Triangles(nearMesh);
                far += Triangles(farMesh);
            }
            for (int i = 0; i < Scarecrows.Length; i++)
            {
                Transform scarecrow = root.Find("Scarecrow_" + i);
                if (scarecrow == null) continue;

                Mesh mesh = scarecrowMeshes.First(m => m.name == Scarecrows[i]);
                SetMesh(scarecrow, mesh, material);
                if (scarecrow.TryGetComponent(out LODGroup group)) group.RecalculateBounds();
                near += Triangles(mesh);
            }

            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Debug.Log($"[Fields] Đã thay {Fields.Length} ruộng và {Scarecrows.Length} bù nhìn: {near} tam giác khi ở gần, ruộng ở xa còn {far}. "
                + $"Kích thước lúa chín {fieldMeshes.First(m => m.name == "RiceField_Ripe").bounds}, bù nhìn {scarecrowMeshes[0].bounds}.");
        }

        [MenuItem("Tools/Elementia/Fields/Restore Original")]
        public static void RestoreOriginal()
        {
            if (!TryFindFields(out Transform root)) return;

            var material = AssetDatabase.LoadAssetAtPath<Material>(OldFolder + "/M_Env_Palette.mat");
            foreach (Transform item in root.Cast<Transform>().ToArray())
            {
                bool isField = item.name.StartsWith("RiceField_");
                if (!isField && !item.name.StartsWith("Scarecrow_")) continue;

                Transform far = item.Find(FarName);
                if (far != null) Object.DestroyImmediate(far.gameObject);
                if (isField) item.localRotation = Quaternion.identity;
                MeshRenderer renderer = SetMesh(item, AssetDatabase.LoadAssetAtPath<Mesh>($"{OldFolder}/Meshes/{(isField ? "RiceField" : "Scarecrow")}.asset"), material);
                if (item.TryGetComponent(out LODGroup group))
                {
                    group.SetLODs(new[] { new LOD(0.05f, new Renderer[] { renderer }) });
                    group.RecalculateBounds();
                }
            }
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        }

        private static bool TryFindFields(out Transform root)
        {
            GameObject found = GameObject.Find(FieldsPath);
            root = found != null ? found.transform : null;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Fields] Hãy thoát Play Mode trước.");
                return false;
            }
            if (root == null) Debug.LogError($"[Fields] Scene đang mở không có {FieldsPath}.");
            return root != null;
        }

        private static Mesh[] LoadMeshes(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
            {
                Debug.LogError($"[Fields] Không tìm thấy {path}.");
                return new Mesh[0];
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
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();
        }

        /// <summary>Dùng bảng màu của nhà, và lấy bóng nhà với cây từ mask đất như nền lát.</summary>
        private static Material PrepareMaterial()
        {
            var house = AssetDatabase.LoadAssetAtPath<Material>(HouseMaterialPath);
            var ground = AssetDatabase.LoadAssetAtPath<Material>(GroundBuilder.MaterialPath);
            if (house == null || ground == null)
            {
                Debug.LogError("[Fields] Thiếu material nhà hoặc material đất. Hãy chạy Houses > Optimize và Ground > Build trước.");
                return null;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(house);
                material.SetFloat("_Cull", (float)CullMode.Back);
                material.SetFloat("_OcclusionStrength", 0.8f);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.SetFloat("_GroundShade", 1f);
            material.EnableKeyword("_GROUND_SHADE");
            material.SetTexture("_RoadMask", ground.GetTexture("_RoadMask"));
            material.SetVector("_MaskRect", ground.GetVector("_MaskRect"));
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static Transform FarChild(Transform field)
        {
            Transform far = field.Find(FarName);
            if (far == null)
            {
                far = new GameObject(FarName, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                far.SetParent(field, false);
            }
            far.gameObject.layer = field.gameObject.layer;
            GameObjectUtility.SetStaticEditorFlags(far.gameObject, GameObjectUtility.GetStaticEditorFlags(field.gameObject));
            return far;
        }

        private static MeshRenderer SetMesh(Transform target, Mesh mesh, Material material)
        {
            target.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = target.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        private static void SetLods(Transform field, Renderer near, Renderer far)
        {
            if (!field.TryGetComponent(out LODGroup group)) group = field.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.5f, new[] { near }), new LOD(0.01f, new[] { far }) });
            group.RecalculateBounds();
            group.SetLODs(new[] { new LOD(ScreenHeight(group.size, FarDistance), new[] { near }), new LOD(ScreenHeight(group.size, CullDistance), new[] { far }) });
        }

        private static float ScreenHeight(float size, float distance) =>
            Mathf.Clamp(size / (2f * distance * Mathf.Tan(30f * Mathf.Deg2Rad)), 0.005f, 0.95f);

        private static int Triangles(Mesh mesh) => (int)mesh.GetIndexCount(0) / 3;
    }
}
