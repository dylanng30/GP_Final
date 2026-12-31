using System.Collections.Generic;
using System.Linq;
using Game.Editor.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Game.Editor.Ground
{
    /// <summary>
    /// Bake bóng nắng và bóng tối ở chân nhà, cây, đá lên mặt đất đảo làng. Kết quả nằm trong kênh A của mask đất
    /// nên khi chơi không tốn thêm lần đọc texture nào, và mức Low không có bóng thời gian thực vẫn thấy bóng.
    /// Chạy lại sau khi dời nhà, cây, đá hoặc đổi hướng mặt trời.
    /// </summary>
    public static class GroundShadowBaker
    {
        private const string PavingMaterialPath = "Assets/_Project/02_Art/3D/Environment/Ground/M_Paving_Village.mat";
        private const string PavingShader = "Game/Environment/PaletteLit";
        private const string TreeRoot = "Trees_Density";

        // Nền lát nằm đè lên đất, nên bóng phải tính trên mặt của chúng.
        private static readonly string[] PavingPaths =
        {
            "Zone_01_StartingPoint_Plaza/Plaza_Paving",
            "Zone_02_Village/Paved_Avenue_and_Forecourt",
            "Zone_08_BossStage1_HeartOfTheGrove/BossStage1_Floor",
        };

        // Số cụm cỏ, bụi, hoa thay đổi theo mức chất lượng, nên bóng của chúng sẽ nằm trơ trên đất nếu bake vào.
        private static readonly string[] VegetationRoots = { "Grass_Density", "Bush_Density" };
        private static readonly string[] FlowerPrefixes = { "Flower01", "Flowers01" };

        // Ruộng lúa nhận bóng nhà và cây từ mask này, nên tự nó không được đổ bóng vào mask.
        private const string RiceFieldPrefix = "RiceField_";

        private const int SunSamples = 16;
        private const float SunSpread = 1.1f;
        private const int SkySamples = 48;
        private const int SunMapSize = 4096;
        private const int SkyMapSize = 2048;
        private const float OcclusionStrength = 0.8f;
        private const float CasterHeight = 45f;

        [MenuItem("Tools/Elementia/Ground/Bake Shadows")]
        public static void Bake()
        {
            if (!GroundBuilder.TryFindTerrain(out Transform terrain)) return;

            Transform map = terrain.parent;
            Transform ground = terrain.Find(GroundBuilder.GroundName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(GroundBuilder.MaterialPath);
            string folder = terrain.gameObject.scene.path.Replace(".unity", "");
            GroundPaintWindow.SaveOpenWindow();
            Color32[] road = GroundMask.Load(GroundMask.BasePath(folder));
            Light sun = RenderSettings.sun;
            if (ground == null || material == null || road == null || sun == null)
            {
                Debug.LogError("[Ground] Cần chạy Tools > Elementia > Ground > Build trước, và scene phải có Sun Source.");
                return;
            }

            Vector4 rect = material.GetVector("_MaskRect");
            var area = new Bounds(
                new Vector3(rect.x + GroundMask.WorldSize * 0.5f, 0f, rect.y + GroundMask.WorldSize * 0.5f),
                new Vector3(GroundMask.WorldSize, CasterHeight * 2f, GroundMask.WorldSize));
            MeshRenderer[] paving = PavingPaths.Select(map.Find).Where(t => t != null).Select(t => t.GetComponent<MeshRenderer>()).ToArray();
            MeshRenderer[] surfaces = ground.GetComponentsInChildren<MeshRenderer>().Concat(paving).ToArray();
            List<ShadeBaker.Caster> casters = Casters(map, area);

            using (var baker = new ShadeBaker())
            {
                var (positions, normals) = baker.RenderSurface(surfaces.SelectMany(ToCasters), rect, GroundMask.Size);
                try
                {
                    float[] sunlight = baker.Bake(positions, normals, ShadeBaker.SunDirections(-sun.transform.forward, SunSamples, SunSpread),
                        casters, area, SunMapSize, 0.2f, 0.12f, false, 1f);
                    float[] sky = baker.Bake(positions, normals, ShadeBaker.SkyDirections(SkySamples),
                        casters, area, SkyMapSize, 0.25f, 0.15f, true, 1f);
                    for (int i = 0; i < road.Length; i++)
                    {
                        float shade = Mathf.Lerp(1f, sunlight[i], sun.shadowStrength) * Mathf.Lerp(1f, sky[i], OcclusionStrength);
                        road[i].a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(shade));
                    }
                }
                finally
                {
                    Object.DestroyImmediate(positions);
                    Object.DestroyImmediate(normals);
                }
            }

            GroundMask.WritePng(GroundMask.BasePath(folder), road);
            AssetDatabase.ImportAsset(GroundMask.BasePath(folder));
            Texture2D mask = GroundMask.SaveComposite(folder, road, GroundMask.Load(GroundMask.PaintPath(folder)));
            ApplyPavingMaterial(paving, mask, rect);
            int trees = DisableTreeShadows(map, area);
            GroundPaintWindow.ReloadOpenWindow();
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            Debug.Log($"[Ground] Đã bake bóng tĩnh từ {casters.Count} mảnh vật chắn. Tắt bóng thời gian thực của {trees} mảnh cây vì bóng đã nằm trên đất.");
        }

        internal static IEnumerable<ShadeBaker.Caster> ToCasters(MeshRenderer renderer)
        {
            Mesh mesh = renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null) yield break;

            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < Mathf.Min(mesh.subMeshCount, materials.Length); i++)
            {
                Material material = materials[i];
                if (material == null || material.name.Contains("Water")) continue;

                bool isClipped = material.HasProperty("_AlphaClip") && material.HasProperty("_Albedo") && material.GetFloat("_AlphaClip") > 0.5f;
                yield return new ShadeBaker.Caster
                {
                    mesh = mesh,
                    submesh = i,
                    matrix = renderer.localToWorldMatrix,
                    clipMap = isClipped ? material.GetTexture("_Albedo") : null,
                };
            }
        }

        private static List<ShadeBaker.Caster> Casters(Transform map, Bounds area)
        {
            // Mỗi LODGroup bật sẵn mọi mức, chỉ lấy mức chi tiết nhất.
            var lowerLods = new HashSet<Renderer>(map.GetComponentsInChildren<LODGroup>().SelectMany(g => g.GetLODs().Skip(1)).SelectMany(l => l.renderers));
            return map.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.enabled && !lowerLods.Contains(r) && r.bounds.Intersects(area) && !IsVegetation(r.transform, map))
                .SelectMany(ToCasters).ToList();
        }

        internal static bool IsVegetation(Transform item, Transform map)
        {
            for (Transform t = item; t != null && t != map; t = t.parent)
            {
                if (VegetationRoots.Contains(t.name) || t.name.StartsWith(RiceFieldPrefix) || FlowerPrefixes.Any(t.name.StartsWith)) return true;
            }
            return false;
        }

        private static void ApplyPavingMaterial(MeshRenderer[] paving, Texture2D mask, Vector4 rect)
        {
            if (paving.Length == 0) return;

            var material = AssetDatabase.LoadAssetAtPath<Material>(PavingMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find(PavingShader));
                material.SetTexture("_BaseMap", paving[0].sharedMaterial.mainTexture);
                material.SetFloat("_Cull", (float)CullMode.Back);
                AssetDatabase.CreateAsset(material, PavingMaterialPath);
            }
            material.SetFloat("_GroundShade", 1f);
            material.EnableKeyword("_GROUND_SHADE");
            material.SetTexture("_RoadMask", mask);
            material.SetVector("_MaskRect", rect);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            foreach (MeshRenderer renderer in paving) renderer.sharedMaterial = material;
        }

        private static int DisableTreeShadows(Transform map, Bounds area)
        {
            Transform root = map.Find(TreeRoot);
            if (root == null) return 0;

            MeshRenderer[] trees = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.bounds.Intersects(area)).ToArray();
            foreach (MeshRenderer tree in trees)
            {
                tree.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(tree);
            }
            return trees.Length;
        }
    }
}
