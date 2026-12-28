using System.Collections.Generic;
using System.IO;
using System.Linq;
using Dylanng;
using Game.Quests;
using Game.Utilities;
using Game.World;
using Unity.AI.Navigation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game.Editor.Quests
{
    /// <summary>
    /// Đặt NPC, địa điểm, vật nhiệm vụ và cổng vào Elementia_Map, dưới root "---QUESTS---".
    /// Menu: Tools > Elementia > Quests > Setup Scene. Chạy lại chỉ thêm thứ còn thiếu, không dời thứ đã có,
    /// nên chỉnh tay thoải mái. Muốn tool đặt lại một object thì xóa nó rồi chạy lại.
    /// </summary>
    public static class QuestSceneSetup
    {
        private const string MapScenePath = "Assets/_Project/01_Scenes/Map/Elementia_Map.unity";
        private const string RootName = "---QUESTS---";
        private const string MapRootName = "ELEMENTIA_MAP";

        private const string PrefabFolder = "Assets/_Project/02_Prefabs/NPC";
        private const string NpcPrefabPath = PrefabFolder + "/NPC_Capsule.prefab";
        private const string PickupPrefabPath = PrefabFolder + "/QuestPickup.prefab";
        private const string FlamePrefabPath = PrefabFolder + "/QuestFlame.prefab";
        private const string GatePrefabPath = PrefabFolder + "/QuestGate.prefab";
        private const string LabelFontPath = "Assets/_Project/Game/UI_Global/GameplayHud/Fonts/IBMPlexSans-Regular TMP.asset";
        private const string LabelMaterialPath = "Assets/_Project/Game/UI_Global/GameplayHud/Fonts/IBMPlexSans-Regular Outline.mat";

        private const int RoadArea = 3;
        private const float OffRoadCost = 2.5f;
        private static readonly string[] RoadNameHints = { "Path_", "Paving", "Avenue" };
        private const string NavMeshPath = "Assets/_Project/01_Scenes/Map/Elementia_Map/NavMesh-Quests.asset";

        private const float NpcRadius = 0.5f;
        private const float NpcHeight = 2f;

        private static Transform _root;
        private static GameObject _map;

        [MenuItem("Tools/Elementia/Quests/Setup Scene")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            Scene scene = SceneManager.GetSceneByPath(MapScenePath);
            if (!scene.isLoaded)
            {
                Debug.LogError("[Quests] Hãy mở Elementia_Map trước.");
                return;
            }

            _map = scene.GetRootGameObjects().First(go => go.name == MapRootName);
            GameObject root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(root, scene);
            }
            _root = root.transform;

            BuildPrefabs();
            Physics.SyncTransforms();
            SetupManager();
            SetupNpcs();
            SetupLocations();
            SetupObjects();
            SetupGates();
            SetupWalkways();
            SetupPathView();
            BakeNavMesh();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Quests] Đã đặt NPC, địa điểm, vật nhiệm vụ và cổng vào map.");
        }

        [MenuItem("Tools/Elementia/Quests/Reset Save")]
        public static void ResetSave()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Quests] Hãy thoát Play Mode trước khi xóa tiến độ.");
                return;
            }
            PlayerPrefs.DeleteKey(Constants.QUEST_KEY);
            PlayerPrefs.Save();
            Debug.Log("[Quests] Đã xóa tiến độ nhiệm vụ.");
        }

        // ---------------- Scene ----------------

        private static void SetupManager()
        {
            if (_root.Find("QuestManager") != null) return;

            var manager = new GameObject("QuestManager").AddComponent<QuestManager>();
            manager.transform.SetParent(_root, false);
            QuestUiBuilder.Assign(manager, ("database", AssetDatabase.LoadAssetAtPath<QuestDatabaseSO>(QuestContentBuilder.DatabasePath)));
        }

        private static void SetupNpcs()
        {
            Transform group = Group("Npcs");
            Vector3 playerSpawn = Find("PlayerSpawn").position;

            // Màu theo chú thích trong sơ đồ luồng nhiệm vụ của tài liệu.
            PlaceNpc(group, "NPC_N001_Bramwell", QuestContentBuilder.Bramwell, new Vector3(-6.6f, 0.4f, 93.4f), playerSpawn, new Color(0.84f, 0.63f, 0.22f));
            PlaceNpc(group, "NPC_N002_Mirel", QuestContentBuilder.Mirel, new Vector3(23f, 0.1f, 106.6f), playerSpawn, new Color(0.3f, 0.66f, 0.38f));
            PlaceNpc(group, "NPC_N003_Pell", QuestContentBuilder.Pell, new Vector3(35.4f, 0.1f, 106.6f), playerSpawn, new Color(0.89f, 0.49f, 0.23f));
            PlaceNpc(group, "NPC_N004_Rowan", QuestContentBuilder.Rowan, new Vector3(-48f, 0.1f, 98f), playerSpawn, new Color(0.54f, 0.38f, 0.24f));
            PlaceNpc(group, "NPC_N005_Bolt", QuestContentBuilder.Bolt, new Vector3(5.6f, 0.1f, 41.5f), new Vector3(8f, 0f, 46f), new Color(0.72f, 0.24f, 0.24f));

            // Nhân vật cốt truyện, chỉ hiện khi có mục tiêu nói chuyện với họ.
            PlaceNpc(group, "NPC_G001_Elderthorn", QuestContentBuilder.Elderthorn, Find("CombatArea_6_Jungle_MarshHeart").position, playerSpawn, new Color(0.35f, 0.5f, 0.25f), true);
            PlaceNpc(group, "NPC_G002_Kael", QuestContentBuilder.Kael, new Vector3(-42f, 1.5f, -133f), Find("BossSpawn").position, new Color(0.95f, 0.35f, 0.15f), true);
        }

        private static void PlaceNpc(Transform group, string name, string npcId, Vector3 point, Vector3 lookAt, Color color, bool storyOnly = false)
        {
            if (group.Find(name) != null) return;

            GameObject npc = Spawn(NpcPrefabPath, name, group, point, NpcRadius, NpcHeight);
            Vector3 direction = lookAt - npc.transform.position;
            npc.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 0f);

            var serialized = new SerializedObject(npc.GetComponent<QuestNpc>());
            serialized.FindProperty("npcId").stringValue = npcId;
            serialized.FindProperty("visibleOnlyWhenTargeted").boolValue = storyOnly;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var database = AssetDatabase.LoadAssetAtPath<QuestDatabaseSO>(QuestContentBuilder.DatabasePath);
            npc.transform.Find("Content/NameLabel").GetComponent<TMP_Text>().text = database.GetNpcName(npcId);
            npc.transform.Find("Content/Model").GetComponent<Renderer>().sharedMaterial = Material(name, color);
        }

        private static void SetupLocations()
        {
            Transform group = Group("Locations");
            void Add(string id, Vector3 center, float radius)
            {
                if (group.Find(id) != null) return;
                var location = new GameObject(id).AddComponent<QuestLocation>();
                location.transform.SetParent(group, false);
                location.transform.position = center;
                var serialized = new SerializedObject(location);
                serialized.FindProperty("locationId").stringValue = id;
                serialized.FindProperty("radius").floatValue = radius;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            Add("LOC_PLAZA", new Vector3(0f, 0.3f, 104f), 18f);
            Add("LOC_MARKET", new Vector3(29f, 0f, 107f), 12f);
            Add("LOC_FORESTEDGE", At("CombatArea_5_Jungle_ForestEdge"), 16f);
            Add("LOC_MARSH", At("CombatArea_6_Jungle_MarshHeart"), 16f);
            Add("LOC_MIRRORLAKE", At("CombatArea_7_Jungle_MirrorLake_Elite"), 18f);
            Add("LOC_JUNGLETRAIL", At("CombatArea_8_Jungle_Trail"), 16f);
            Add("LOC_VINERUINS", At("CombatArea_9_Jungle_VineRuins"), 16f);
            Add("LOC_CANOPY", At("CombatArea_10_Jungle_CanopyHollow_Elite"), 16f);
            Add("LOC_GROVE_SHRINE", At("Checkpoint_PreBossShrine_Stage1"), 10f);
            Add("LOC_GROVE_ARENA", At("CombatArea_11_BossStage1_HeartOfTheGrove"), 22f);
            Add("LOC_WAYSIDE", At("Checkpoint_WaysideShrine"), 8f);
            Add("LOC_WILDS", At("CombatArea_4_WildsSkirmish"), 12f);
            Add("LOC_VIEWPOINT", At("Viewpoint_Bench"), 6f);
            Add("LOC_VOLCANO", At("BurntGate_VolcanoBorder"), 12f);
            Add("LOC_ASHFIELD", At("CombatArea_0_AshField"), 14f);
            Add("LOC_CRYSTAL", At("CombatArea_2_CrystalHollow_Elite"), 20f);
            Add("LOC_LAVALAKE", At("CombatArea_3_LavaLakeOverlook"), 16f);
            Add("LOC_ARCHES", At("Arch_0_Platform"), 14f);
            Add("LOC_OBSIDIAN", At("CombatArea_1_ObsidianRuins"), 16f);
            Add("LOC_FORGE_SHRINE", At("Checkpoint_PreBossShrine"), 9f);
            Add("LOC_BOSS_ARENA", At("BossSpawn"), 20f);

            // Vùng rộng để lọc quái theo khu.
            Add("ZONE_06", At("Marker_Zone_06_JungleWest"), 56f);
            Add("ZONE_07", At("Marker_Zone_07_JungleEast"), 60f);
        }

        private static void SetupObjects()
        {
            Transform group = Group("Objects");

            Vector3 plaza = new Vector3(0f, 0.4f, 104f);
            PlaceObject(group, PickupPrefabPath, "INT_PLAZA_LIGHT", 1, plaza + new Vector3(11f, 0f, 0f), "Chạm", Color.yellow, onTouch: true);
            PlaceObject(group, PickupPrefabPath, "INT_PLAZA_LIGHT", 2, plaza + new Vector3(0f, 0f, 11f), "Chạm", Color.yellow, onTouch: true);
            PlaceObject(group, PickupPrefabPath, "INT_PLAZA_LIGHT", 3, plaza + new Vector3(-11f, 0f, 0f), "Chạm", Color.yellow, onTouch: true);

            Vector3 lake = At("CombatArea_7_Jungle_MirrorLake_Elite");
            Vector3[] leaves = { new Vector3(-12f, 0f, -6f), new Vector3(-9f, 0f, -12f), new Vector3(0f, 0f, -14f), new Vector3(9f, 0f, -10f), new Vector3(13f, 0f, -2f) };
            for (int i = 0; i < leaves.Length; i++)
            {
                PlaceObject(group, PickupPrefabPath, "QI_MOONLEAF", i + 1, lake + leaves[i], "Nhặt Lá Nguyệt Quang", new Color(0.6f, 1f, 0.85f));
            }

            var root = new Color(0.45f, 0.15f, 0.55f);
            PlaceObject(group, PickupPrefabPath, "QI_BLIGHT_ROOT", 1, new Vector3(78f, 0f, 115f), "Nhặt Rễ Hắc Thực", root);
            PlaceObject(group, PickupPrefabPath, "QI_BLIGHT_ROOT", 2, new Vector3(92f, 0f, 105f), "Nhặt Rễ Hắc Thực", root);
            PlaceObject(group, PickupPrefabPath, "QI_BLIGHT_ROOT", 3, new Vector3(86f, 0f, 78f), "Nhặt Rễ Hắc Thực", root);

            PlaceObject(group, PickupPrefabPath, "QI_SAPLING", 1, At("CombatArea_6_Jungle_MarshHeart") + new Vector3(3f, 0f, 3f), "Nhận mầm cây linh hồn", new Color(0.5f, 1f, 0.4f));

            PlaceObject(group, FlamePrefabPath, "INT_GROVE_LANTERN", 1, At("PreBossShrine_Stage1_LanternL"), "Thắp đèn lồng", default, heals: true);
            PlaceObject(group, FlamePrefabPath, "INT_GROVE_LANTERN", 2, At("PreBossShrine_Stage1_LanternR"), "Thắp đèn lồng", default, heals: true);
            PlaceObject(group, FlamePrefabPath, "INT_FORGE_LANTERN", 1, At("PreBossShrine_LanternL"), "Thắp đèn lồng", default, heals: true);

            PlaceObject(group, FlamePrefabPath, "INT_BEACON", 1, new Vector3(13f, 0f, 31f), "Thắp cột hiệu lửa", default);
            PlaceObject(group, FlamePrefabPath, "INT_BEACON", 2, new Vector3(-1f, 0f, 9f), "Thắp cột hiệu lửa", default);
            PlaceObject(group, FlamePrefabPath, "INT_BEACON", 3, new Vector3(-5f, 0f, -10f), "Thắp cột hiệu lửa", default);

            PlaceObject(group, PickupPrefabPath, "QI_JOURNAL", 1, At("Arch_0_Platform") + new Vector3(-4f, 0.5f, 0f), "Nhặt trang nhật ký", Color.white);
            PlaceObject(group, PickupPrefabPath, "QI_JOURNAL", 2, At("CombatArea_1_ObsidianRuins"), "Nhặt trang nhật ký", Color.white);
            PlaceObject(group, PickupPrefabPath, "QI_TOOLBOX", 1, At("CombatArea_2_CrystalHollow_Elite") + new Vector3(4f, 0f, 3f), "Nhặt hộp đồ nghề", new Color(0.85f, 0.3f, 0.2f));
        }

        private static void PlaceObject(Transform group, string prefabPath, string targetId, int index, Vector3 point, string prompt,
            Color color, bool onTouch = false, bool heals = false)
        {
            string key = $"{targetId}_{index}";
            if (group.Find(key) != null) return;

            GameObject item = Spawn(prefabPath, key, group, point, 0.4f, 1.2f);
            var serialized = new SerializedObject(item.GetComponent<QuestInteractable>());
            serialized.FindProperty("targetId").stringValue = targetId;
            serialized.FindProperty("key").stringValue = key;
            serialized.FindProperty("prompt").stringValue = prompt;
            serialized.FindProperty("triggersOnTouch").boolValue = onTouch;
            serialized.FindProperty("healsParty").boolValue = heals;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            if (prefabPath == PickupPrefabPath) item.transform.Find("Ready").GetComponent<Renderer>().sharedMaterial = Material(targetId, color, isUnlit: true);
        }

        private static void SetupGates()
        {
            Transform group = Group("Gates");
            Vector3 grove = At("CombatArea_11_BossStage1_HeartOfTheGrove");
            Vector3 forge = At("BossSpawn");

            PlaceGate(group, "G1", new Vector3(-54f, 0f, 98.5f), 90f, 10f, new Vector3(-46f, 0.2f, 98f), QuestArea.Box(-130f, -56f, 30f, 180f));
            PlaceGate(group, "G2", new Vector3(63f, 0f, 105f), 90f, 10f, new Vector3(56f, 0.2f, 106f), QuestArea.Box(65f, 130f, 30f, 200f));
            PlaceGate(group, "G3", new Vector3(35f, 0.3f, 188.6f), 122f, 9f, new Vector3(42f, 0.4f, 183f), QuestArea.Circle(grove, 23f));
            PlaceGate(group, "G4", At("Village_Gate") + new Vector3(0f, 0f, -2.5f), 0f, 12f, new Vector3(0f, 0.2f, 70f),
                QuestArea.Box(-12f, 30f, -30f, 59f), QuestArea.Box(-135f, 130f, -210f, -20f));
            PlaceGate(group, "G5", new Vector3(-33f, 0.8f, -124.5f), 48f, 9f, new Vector3(-25f, 0.8f, -127f), QuestArea.Circle(forge, 21f));
        }

        private static void PlaceGate(Transform group, string gateId, Vector3 position, float yaw, float width, Vector3 returnPoint, params QuestArea[] areas)
        {
            string name = "Gate_" + gateId;
            if (group.Find(name) != null) return;

            var gate = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(GatePrefabPath), group);
            gate.name = name;
            gate.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            gate.transform.Find("Barrier").localScale = new Vector3(width, 5f, 0.4f);

            var serialized = new SerializedObject(gate.GetComponent<QuestGate>());
            serialized.FindProperty("gateId").stringValue = gateId;
            GroundPlacement.TryFindStandingSpot(returnPoint, 0.6f, 2.6f, out Vector3 standing);
            serialized.FindProperty("returnPoint").vector3Value = standing;
            SerializedProperty list = serialized.FindProperty("lockedAreas");
            list.arraySize = areas.Length;
            for (int i = 0; i < areas.Length; i++)
            {
                SerializedProperty area = list.GetArrayElementAtIndex(i);
                area.FindPropertyRelative("Center").vector3Value = areas[i].Center;
                area.FindPropertyRelative("Radius").floatValue = areas[i].Radius;
                area.FindPropertyRelative("HalfSize").vector2Value = areas[i].HalfSize;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- Đường dẫn ----------------

        private static void SetupWalkways()
        {
            Transform group = Group("Walkways");
            PlaceWalkway(group, "Walkway_Bridge", new Vector3(2f, 0f, 60f), new Vector3(7.6f, 0f, 45f), 2.2f);
            PlaceWalkway(group, "Walkway_GroveEntrance", new Vector3(34f, 0f, 189.5f), new Vector3(26f, 0f, 194.5f), 4f);
            // Giữa đảo nối và đảo núi lửa chỉ có hình con đường, không có collider nên hero rơi xuống.
            PlaceWalkway(group, "Walkway_VolcanoBorder", new Vector3(2.4f, 0f, -20f), new Vector3(2.4f, 0f, -32f), 4f);
            PlaceWalkway(group, "Walkway_ForgeArena", new Vector3(-28.5f, 0.5f, -119.5f), new Vector3(-40f, 0.5f, -131f), 3f);
        }

        /// <summary>Đoạn không có mặt đất thì nối thẳng giữa hai bờ.</summary>
        private static void FillGaps(Vector3[] points)
        {
            for (int i = 1; i < points.Length; i++)
            {
                if (!float.IsNaN(points[i].y)) continue;

                int next = System.Array.FindIndex(points, i, point => !float.IsNaN(point.y));
                points[i].y = Mathf.Lerp(points[i - 1].y, points[next].y, 1f / (next - i + 1));
            }
        }

        /// <summary>
        /// Lối đi vô hình bám theo mặt đang có, lấp khe ván và vuốt bậc cao thành dốc thoải.
        /// Cần ở chỗ bậc cao hơn bước chân của hero, nơi cả hero lẫn dữ liệu tìm đường đều bị chặn.
        /// </summary>
        private static void PlaceWalkway(Transform group, string name, Vector3 from, Vector3 to, float width)
        {
            if (group.Find(name) != null) return;

            const float spacing = 0.5f, probeRadius = 0.4f, probeHeight = 1.8f, maxSlope = 0.4f;
            int count = Mathf.CeilToInt(Vector3.Distance(from, to) / spacing) + 1;
            var points = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                points[i] = Vector3.Lerp(from, to, i / (count - 1f));
                bool hasGround = Physics.SphereCast(points[i] + Vector3.up * probeHeight, probeRadius, Vector3.down, out RaycastHit hit, 5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                points[i].y = hasGround ? hit.point.y : float.NaN;
            }
            FillGaps(points);
            // Nâng điểm thấp cạnh điểm cao để không chỗ nào dốc quá maxSlope.
            for (int i = 1; i < count; i++) points[i].y = Mathf.Max(points[i].y, points[i - 1].y - spacing * maxSlope);
            for (int i = count - 2; i >= 0; i--) points[i].y = Mathf.Max(points[i].y, points[i + 1].y - spacing * maxSlope);

            Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized) * (width * 0.5f);
            var vertices = new Vector3[count * 2];
            var triangles = new int[(count - 1) * 6];
            for (int i = 0; i < count; i++)
            {
                Vector3 point = points[i] + Vector3.up * 0.02f;
                vertices[i * 2] = point - side;
                vertices[i * 2 + 1] = point + side;
                if (i == count - 1) break;

                int v = i * 2, t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            string path = $"{Path.GetDirectoryName(NavMeshPath)}/{name}.asset".Replace((char)92, (char)47);
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            Transform walkway = Child(name, group, Vector3.zero);
            walkway.gameObject.layer = LayerMask.NameToLayer("Ground");
            walkway.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void SetupPathView()
        {
            if (_root.Find("QuestPath") != null) return;

            GameObject path = Child("QuestPath", _root, Vector3.zero).gameObject;
            path.AddComponent<QuestPathView>();
            var renderer = path.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = PathMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Material PathMaterial()
        {
            const string texturePath = PrefabFolder + "/Materials/QuestPathArrow.png";
            if (!File.Exists(texturePath))
            {
                File.WriteAllBytes(texturePath, CreateArrowTexture().EncodeToPNG());
                AssetDatabase.ImportAsset(texturePath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }

            // Shader hạt dùng màu đỉnh, cần để làm mờ hai đầu dải.
            Material material = Material("QuestPath", new Color(0.25f, 0.95f, 1f, 0.98f), isUnlit: true);
            material.shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Mũi tên chữ V chỉ sang phải (chiều dài của dải), viền mềm.</summary>
        private static Texture2D CreateArrowTexture()
        {
            const int size = 128;
            const float thickness = 0.17f, softness = 0.03f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = Mathf.Abs((y + 0.5f) / size - 0.5f) * 2f;
                    float distance = Mathf.Abs(u - (0.72f - v * 0.4f)) - thickness * 0.5f;
                    float alpha = Mathf.Clamp01(-distance / softness + 0.5f) * Mathf.Clamp01((0.92f - v) / softness);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply();
            return texture;
        }

        /// <summary>Dựng lại dữ liệu tìm đường từ collider của map. Chạy lại sau mỗi lần sửa địa hình, nhà, đá.</summary>
        [MenuItem("Tools/Elementia/Quests/Bake Paths")]
        public static void BakeNavMesh()
        {
            GameObject root = GameObject.Find(RootName);
            if (root == null)
            {
                Debug.LogError("[Quests] Hãy chạy Setup Scene trước.");
                return;
            }
            MatchAgentToHero();
            Physics.SyncTransforms();

            Transform holder = root.transform.Find("Navigation") ?? Child("Navigation", root.transform, Vector3.zero);
            if (!holder.TryGetComponent(out NavMeshSurface surface)) surface = holder.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            // Ignore Raycast là NPC và tường cổng: cổng sẽ mở nên không được cắt đường.
            surface.layerMask = ~LayerMask.GetMask("Hero", "Monster", "UI", "Ignore Raycast", "Water");

            foreach (Transform walkway in root.transform.Find("Walkways")) SetRoadArea(walkway.gameObject);
            List<GameObject> roads = MarkRoads();
            surface.BuildNavMesh();
            foreach (GameObject road in roads) Object.DestroyImmediate(road);

            var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
            if (existing != null && existing != surface.navMeshData) AssetDatabase.DeleteAsset(NavMeshPath);
            if (!AssetDatabase.Contains(surface.navMeshData)) AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
            EditorUtility.SetDirty(surface);
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[Quests] Đã dựng dữ liệu tìm đường.");
        }

        /// <summary>Agent phải to và trèo thấp như CharacterController của hero, không thì đường đi qua chỗ hero không lọt.</summary>
        private static void MatchAgentToHero()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
            SerializedProperty agent = settings.FindProperty("m_Settings").GetArrayElementAtIndex(0);
            agent.FindPropertyRelative("agentRadius").floatValue = 0.6f;
            agent.FindPropertyRelative("agentHeight").floatValue = 2.6f;
            agent.FindPropertyRelative("agentSlope").floatValue = 45f;
            agent.FindPropertyRelative("agentClimb").floatValue = 0.3f;

            // Đi trên cỏ tốn hơn đi đường, nên hero chạy theo đường của map trừ khi đường vòng quá xa.
            SerializedProperty areas = settings.FindProperty("areas");
            areas.GetArrayElementAtIndex(0).FindPropertyRelative("cost").floatValue = OffRoadCost;
            areas.GetArrayElementAtIndex(RoadArea).FindPropertyRelative("name").stringValue = "Road";
            areas.GetArrayElementAtIndex(RoadArea).FindPropertyRelative("cost").floatValue = 1f;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Đường trong map chỉ có hình, không có collider. Tạo bản sao tạm có collider mang vùng Road cho lúc dựng dữ liệu, xong thì xóa.
        /// </summary>
        private static List<GameObject> MarkRoads()
        {
            var roads = new List<GameObject>();
            var meshes = new List<Mesh>();
            foreach (MeshFilter filter in GameObject.Find(MapRootName).GetComponentsInChildren<MeshFilter>())
            {
                if (!RoadNameHints.Any(filter.name.Contains)) continue;

                meshes.Add(DrapeOnGround(filter));
            }

            // Thêm collider sau khi đã ép hết, để đường này không bị đặt lên trên đường khác.
            foreach (Mesh mesh in meshes)
            {
                var road = new GameObject("TempRoad");
                road.AddComponent<MeshCollider>().sharedMesh = mesh;
                SetRoadArea(road);
                roads.Add(road);
            }
            return roads;
        }

        private static void SetRoadArea(GameObject target)
        {
            NavMeshModifier modifier = target.TryGetComponent(out NavMeshModifier existing) ? existing : target.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = RoadArea;
        }

        /// <summary>
        /// Ép từng đỉnh của hình con đường xuống đất và bỏ phần bắc qua cầu, khe núi. Phần lơ lửng sẽ thành một tầng riêng
        /// che mất khoảng trống trên mặt cầu, làm đứt đường.
        /// </summary>
        private static Mesh DrapeOnGround(MeshFilter road)
        {
            const float maxGap = 0.2f;
            Vector3[] vertices = road.sharedMesh.vertices.Select(road.transform.TransformPoint).ToArray();
            for (int i = 0; i < vertices.Length; i++)
            {
                if (TryFindGround(vertices[i], out float ground)) vertices[i].y = ground + 0.03f;
            }

            int[] source = road.sharedMesh.triangles;
            var triangles = new List<int>();
            for (int i = 0; i < source.Length; i += 3)
            {
                Vector3 center = (vertices[source[i]] + vertices[source[i + 1]] + vertices[source[i + 2]]) / 3f;
                if (!TryFindGround(center, out float ground) || Mathf.Abs(ground - center.y) > maxGap) continue;

                triangles.AddRange(new[] { source[i], source[i + 1], source[i + 2] });
            }
            return new Mesh { indexFormat = road.sharedMesh.indexFormat, vertices = vertices, triangles = triangles.ToArray() };
        }

        private static bool TryFindGround(Vector3 point, out float height)
        {
            bool hasGround = Physics.Raycast(point + Vector3.up, Vector3.down, out RaycastHit hit, 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            height = hit.point.y;
            return hasGround;
        }

        // ---------------- Prefabs ----------------

        /// <summary>Chỉ tạo prefab còn thiếu, để không mất model thật khi nhóm thay capsule.</summary>
        private static void BuildPrefabs()
        {
            Directory.CreateDirectory(PrefabFolder + "/Materials");
            AssetDatabase.Refresh();

            if (!File.Exists(NpcPrefabPath)) SavePrefab(CreateNpc(), NpcPrefabPath);
            if (!File.Exists(PickupPrefabPath)) SavePrefab(CreatePickup(), PickupPrefabPath);
            if (!File.Exists(FlamePrefabPath)) SavePrefab(CreateFlame(), FlamePrefabPath);
            if (!File.Exists(GatePrefabPath)) SavePrefab(CreateGate(), GatePrefabPath);
        }

        private static GameObject CreateNpc()
        {
            var root = new GameObject("NPC_Capsule");
            Transform content = Child("Content", root.transform, Vector3.zero);

            // Ignore Raycast: vẫn chặn hero nhưng camera và tia ngắm đi xuyên qua.
            GameObject model = Primitive(PrimitiveType.Capsule, "Model", content, Vector3.up, Vector3.one, keepCollider: true);
            model.layer = LayerMask.NameToLayer("Ignore Raycast");

            // Lấy transform từ label: gắn TextMeshPro thay Transform cũ bằng RectTransform.
            Transform nameLabel = Label(Child("NameLabel", content, new Vector3(0f, 2.35f, 0f)), 2.2f, Color.white, "NPC").transform;

            Transform iconAnchor = Child("IconAnchor", content, new Vector3(0f, 3.05f, 0f));
            TMP_Text symbol = Label(Child("Symbol", iconAnchor, Vector3.zero), 9f, Color.yellow, "!");
            symbol.fontStyle = FontStyles.Bold;
            GameObject diamond = Primitive(PrimitiveType.Cube, "Diamond", iconAnchor, Vector3.zero, new Vector3(0.42f, 0.42f, 0.05f), keepCollider: false);
            diamond.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            diamond.GetComponent<Renderer>().sharedMaterial = Material("NpcMarker", Color.white, isUnlit: true);

            var view = root.AddComponent<NpcMarkerView>();
            QuestUiBuilder.Assign(view, ("iconAnchor", iconAnchor), ("symbol", symbol), ("diamond", diamond.GetComponent<Renderer>()), ("nameLabel", nameLabel));
            QuestUiBuilder.Assign(root.AddComponent<QuestNpc>(), ("content", content.gameObject), ("markerView", view));
            return root;
        }

        private static GameObject CreatePickup()
        {
            var root = new GameObject("QuestPickup");
            GameObject ready = Primitive(PrimitiveType.Sphere, "Ready", root.transform, new Vector3(0f, 0.7f, 0f), Vector3.one * 0.6f, keepCollider: false);
            QuestUiBuilder.Assign(root.AddComponent<QuestInteractable>(), ("readyVisual", ready));
            return root;
        }

        private static GameObject CreateFlame()
        {
            var root = new GameObject("QuestFlame");
            GameObject ready = Primitive(PrimitiveType.Sphere, "Ready", root.transform, new Vector3(0f, 1.6f, 0f), Vector3.one * 0.5f, keepCollider: false);
            ready.GetComponent<Renderer>().sharedMaterial = Material("FlameReady", new Color(0.4f, 0.75f, 1f), isUnlit: true);

            GameObject used = Primitive(PrimitiveType.Sphere, "Used", root.transform, new Vector3(0f, 1.6f, 0f), Vector3.one * 0.6f, keepCollider: false);
            used.GetComponent<Renderer>().sharedMaterial = Material("FlameLit", new Color(1f, 0.55f, 0.15f), isUnlit: true);
            var light = used.AddComponent<Light>();
            light.color = new Color(1f, 0.6f, 0.25f);
            light.range = 8f;
            light.intensity = 3f;
            used.SetActive(false);

            QuestUiBuilder.Assign(root.AddComponent<QuestInteractable>(), ("readyVisual", ready), ("usedVisual", used));
            return root;
        }

        private static GameObject CreateGate()
        {
            var root = new GameObject("QuestGate");
            GameObject barrier = Primitive(PrimitiveType.Cube, "Barrier", root.transform, new Vector3(0f, 2.5f, 0f), new Vector3(10f, 5f, 0.4f), keepCollider: true);
            barrier.GetComponent<Renderer>().sharedMaterial = Material("BlightBarrier", new Color(0.5f, 0.15f, 0.7f, 0.45f), isUnlit: true);
            barrier.layer = LayerMask.NameToLayer("Ignore Raycast");
            QuestUiBuilder.Assign(root.AddComponent<QuestGate>(), ("barrier", barrier));
            return root;
        }

        private static void SavePrefab(GameObject instance, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
        }

        // ---------------- Helpers ----------------

        private static GameObject Spawn(string prefabPath, string name, Transform parent, Vector3 point, float radius, float height)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), parent);
            instance.name = name;
            if (!GroundPlacement.TryFindStandingSpot(point, radius, height, out Vector3 spot))
            {
                Debug.LogWarning($"[Quests] {name}: không tìm được chỗ trống trên mặt đất, đặt tại điểm gốc.");
            }
            instance.transform.position = spot;
            return instance;
        }

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, bool keepCollider)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            if (!keepCollider) Object.DestroyImmediate(shape.GetComponent<Collider>());
            return shape;
        }

        private static TMP_Text Label(Transform holder, float size, Color color, string text)
        {
            var label = holder.gameObject.AddComponent<TextMeshPro>();
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LabelFontPath);
            label.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(LabelMaterialPath);
            label.rectTransform.sizeDelta = new Vector2(5f, 1f);
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = text;
            return label;
        }

        private static Material Material(string name, Color color, bool isUnlit = false)
        {
            string path = $"{PrefabFolder}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            material = new Material(Shader.Find(isUnlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            if (color.a < 1f)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Transform Group(string name) => _root.Find(name) ?? Child(name, _root, Vector3.zero);

        private static Transform Child(string name, Transform parent, Vector3 position)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private static Vector3 At(string markerName) => Find(markerName).position;

        private static Transform Find(string markerName)
        {
            Transform marker = _map.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == markerName);
            if (marker == null) throw new System.InvalidOperationException("[Quests] Map thiếu marker " + markerName);
            return marker;
        }
    }
}
