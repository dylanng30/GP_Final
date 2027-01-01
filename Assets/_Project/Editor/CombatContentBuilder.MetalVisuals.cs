using Game.Combat.Abilities.Effects;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor.Combat
{
    /// <summary>Dựng prefab tia sét cho skill hệ Kim.</summary>
    public static partial class CombatContentBuilder
    {
        private const string LightningArcPrefabPath = CombatPrefabFolder + "/LightningArc.prefab";
        private const string ConeWavePrefabPath = CombatPrefabFolder + "/ConeWave.prefab";
        private const string LightningMaterialPath = "Assets/Epic Toon FX/Materials/Misc/Magic/magic_line_ADD.mat";

        private const float LightningWidth = 0.38f;
        private static readonly Color LightningCoreColor = new Color(1f, 1f, 0.85f, 1f);
        private static readonly Color LightningEdgeColor = new Color(1f, 0.72f, 0.12f, 1f);

        private static LightningArc BuildLightningArcPrefab()
        {
            var arcObject = new GameObject("LightningArc");

            var line = arcObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = LightningWidth;
            line.numCapVertices = 2;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(LightningMaterialPath);
            line.colorGradient = new Gradient
            {
                colorKeys = new[]
                {
                    new GradientColorKey(LightningCoreColor, 0f),
                    new GradientColorKey(LightningEdgeColor, 0.5f),
                    new GradientColorKey(LightningCoreColor, 1f)
                },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            };

            arcObject.AddComponent<LightningArc>();
            return SavePrefab<LightningArc>(arcObject, LightningArcPrefabPath);
        }

        /// <summary>Lưu đè prefab theo đường dẫn cũ để giữ GUID, rồi xóa object tạm.</summary>
        private static T SavePrefab<T>(GameObject source, string path) where T : Component
        {
            EnsureFolder(CombatPrefabFolder);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
            Object.DestroyImmediate(source);
            return prefab.GetComponent<T>();
        }
    }
}
