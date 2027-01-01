using Game.Combat;
using Game.Shaders.WorldProgressBar;
using Game.UIs.Hud;
using Game.UIs.Widgets;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Game.Editor.Combat
{
    public static partial class CombatContentBuilder
    {
        private const string GameplayHudPrefabPath = "Assets/_Project/Game/UI_Global/GameplayHud/GameplayHud.prefab";
        private const string TransformButtonName = "TransformCastButton";
        private const string FormTimerSpritePath = "Assets/_Project/Game/UI_Global/GameplayHud/FormTimerRing.png";
        private const float TransformButtonScale = 0.82f;
        private static readonly Vector2 TransformButtonPosition = new Vector2(-640f, 318f);
        private static readonly Color TransformAccent = new Color(1f, 0.8f, 0.32f);

        private const string HealthBarName = "ActorHealthBar";
        private const string HealthBarPrefabPath = "Assets/_Project/03_Prefabs/Combat/ActorHealthBar.prefab";
        private const string HealthBarMaterialPath = "Assets/_Project/04_Shaders/WorldProgressBar/WorldProgressBar_Material.mat";
        private const string DummyBotPrefabPath = "Assets/_Project/03_Prefabs/Hero/DummyBot.prefab";
        private static readonly Vector3 HealthBarScale = new Vector3(1.2f, 0.12f, 1f);
        private static readonly Vector3 DummyHealthBarPosition = new Vector3(0f, 2.45f, 0f);
        private static readonly Color HealthBarFillColor = new Color(0.9f, 0.15f, 0.15f);
        private static readonly Color HealthBarBackgroundColor = new Color(0.1f, 0.1f, 0.1f);

        private const string UiManagerPrefabPath = "Assets/_Project/Game/UI_Global/CoreWidgets/UI_Manager.prefab";
        private const string LookSwipeAreaName = "LookSwipeArea";

        private static void BuildHud() => BuildTransformButton();

        /// <summary>
        /// Nút biến hình, chỉ hiện với hero có skill ở slot Transform (Kim). Nhỏ hơn hai nút chiêu, có nhãn
        /// và vòng đếm thời gian dạng lớn để không lẫn với chiêu.
        /// </summary>
        private static void BuildTransformButton()
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(GameplayHudPrefabPath))
            {
                GameObject root = scope.prefabContentsRoot;
                var hud = new SerializedObject(root.GetComponent<GameplayHud>());
                SerializedProperty skillButtons = hud.FindProperty("skillButtons");

                var button = (SkillCastButton)skillButtons.GetArrayElementAtIndex(AbilitySlot.Transform).objectReferenceValue;
                button.name = TransformButtonName;

                var rect = (RectTransform)button.transform;
                rect.anchoredPosition = TransformButtonPosition;
                rect.localScale = Vector3.one * TransformButtonScale;

                ImportAsSprite(FormTimerSpritePath);
                Image ring = GetOrAddChild<Image>(rect, "FormTimer");
                ring.rectTransform.sizeDelta = Vector2.one * 176f;
                ring.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(FormTimerSpritePath);
                ring.color = TransformAccent;
                ring.type = Image.Type.Filled;
                ring.fillMethod = Image.FillMethod.Radial360;
                ring.fillOrigin = (int)Image.Origin360.Top;
                ring.raycastTarget = false;
                ring.transform.SetAsFirstSibling();

                TextMeshProUGUI cooldown = button.GetComponentInChildren<TextMeshProUGUI>(true);
                TextMeshProUGUI label = GetOrAddChild<TextMeshProUGUI>(rect, "Label");
                label.font = cooldown.font;
                label.fontSharedMaterial = cooldown.fontSharedMaterial;
                label.text = "Biến hình";
                label.fontSize = 28f;
                label.color = TransformAccent;
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.raycastTarget = false;
                label.rectTransform.sizeDelta = new Vector2(180f, 36f);
                label.rectTransform.anchoredPosition = new Vector2(0f, -98f);

                if (!button.TryGetComponent(out TransformButtonState state)) state = button.gameObject.AddComponent<TransformButtonState>();
                var serializedState = new SerializedObject(state);
                serializedState.FindProperty("timerRing").objectReferenceValue = ring;
                serializedState.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ImportAsSprite(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType == TextureImporterType.Sprite) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        private static T GetOrAddChild<T>(Transform parent, string childName) where T : Component
        {
            Transform existing = parent.Find(childName);
            if (existing != null) return existing.GetComponent<T>();

            var child = new GameObject(childName, typeof(RectTransform), typeof(CanvasRenderer), typeof(T)) { layer = parent.gameObject.layer };
            child.transform.SetParent(parent, false);
            return child.GetComponent<T>();
        }

        /// <summary>Dựng prefab thanh máu từ shader WorldProgressBar rồi gắn vào DummyBot nếu chưa có.</summary>
        public static void BuildHealthBar()
        {
            var healthBar = new GameObject(HealthBarName);
            healthBar.transform.localScale = HealthBarScale;
            healthBar.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            var meshRenderer = healthBar.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(HealthBarMaterialPath);
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var barController = healthBar.AddComponent<WorldProgressBar_ShaderController>();
            var serializedBar = new SerializedObject(barController);
            serializedBar.FindProperty("sRenderer").objectReferenceValue = meshRenderer;
            serializedBar.FindProperty("progressColor").colorValue = HealthBarFillColor;
            serializedBar.FindProperty("backgroundColor").colorValue = HealthBarBackgroundColor;
            serializedBar.ApplyModifiedPropertiesWithoutUndo();

            healthBar.AddComponent<ActorHealthBar>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(healthBar, HealthBarPrefabPath);
            Object.DestroyImmediate(healthBar);

            using (var scope = new PrefabUtility.EditPrefabContentsScope(DummyBotPrefabPath))
            {
                GameObject root = scope.prefabContentsRoot;
                if (root.GetComponentInChildren<ActorHealthBar>(true) != null) return;

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                instance.transform.localPosition = DummyHealthBarPosition;
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Content] Đã dựng thanh máu và gắn vào DummyBot.");
        }

        /// <summary>Dựng các điều khiển dùng chung cho PC và mobile. Chạy lại không tạo trùng.</summary>
        public static void BuildPlayerControls()
        {
            BuildGlobalControls();

            AssetDatabase.SaveAssets();
            Debug.Log("[Content] Đã dựng vùng vuốt.");
        }

        private static void BuildGlobalControls()
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(UiManagerPrefabPath))
            {
                GameObject root = scope.prefabContentsRoot;
                if (root.GetComponentInChildren<LookSwipeArea>(true) != null) return;

                CreateLookSwipeArea(root.GetComponentInChildren<Canvas>(true).transform);
            }
        }

        private static void CreateLookSwipeArea(Transform canvas)
        {
            var area = new GameObject(LookSwipeAreaName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LookSwipeArea))
            {
                layer = canvas.gameObject.layer
            };

            var rect = (RectTransform)area.transform;
            rect.SetParent(canvas, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            area.GetComponent<Image>().color = Color.clear;
        }
    }
}
