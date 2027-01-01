using System.Collections.Generic;
using System.Linq;
using Game.Combat.Abilities;
using Game.Combat.Abilities.Effects;
using Game.Combat.Domain;
using Game.Combat.Stats;
using Game.Data.Hero;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Combat
{
    /// <summary>
    /// Skill 2 của Mộc: tường năm vòng gai theo kiểu chiêu cuối của Maokai.
    /// Menu riêng để dựng lại mà không chạy toàn bộ Build.
    /// Menu: Tools > Combat > Build Wood Skill 2
    /// </summary>
    public static partial class CombatContentBuilder
    {
        private const string BrambleModelPath =
            "Assets/_Project/02_Art/3D/MainCharacters/Wood/Wood_000/2112_Skill2_wood_merged.fbx";
        private const string BramblePrefabPath = CombatPrefabFolder + "/BrambleWave.prefab";
        private const float BrambleScale = 2f;

        /// <summary>Xương của từng vòng gai. Trong Unity, Ring_R nằm bên trái và Ring_L nằm bên phải.</summary>
        private static readonly string[] BrambleBones = { "Ring_R2", "Ring_R1", "Ring_C", "Ring_L1", "Ring_L2" };

        [MenuItem("Tools/Combat/Build Wood Skill 2")]
        public static void BuildWoodSkill2Menu()
        {
            BuildWoodSkill2(AssetDatabase.LoadAssetAtPath<StatusDefinitionSO>($"{StatusFolder}/Status_Root.asset"));
            AssetDatabase.SaveAssets();
            Debug.Log("[Content] Đã dựng Skill 2 của Mộc.");
        }

        private static AbilitySO BuildWoodSkill2(StatusDefinitionSO root)
        {
            const float range = 18f;

            return CreateAbility(new AbilitySpec
            {
                AssetName = "Wood_Skill2_Entangle",
                DisplayName = "Rễ Cây Trói Buộc",
                Description = "Gọi năm vòng gai lăn về phía trước, càng lúc càng nhanh. Mỗi vòng dừng ở kẻ địch đầu tiên chạm phải, "
                              + "gây sát thương rồi quấn chặt: không di chuyển, không tấn công được trong 0,75 đến 2,25 giây, đi càng xa trói càng lâu. "
                              + "Trúng kẻ địch giúp bản thân tăng tốc chạy trong 2 giây, giảm dần.",
                Element = GameElement.Wood,
                Cooldown = 10f,
                Range = range,
                Radius = BrambleBones.Length * BrambleScale * 0.5f,
                Indicator = SkillIndicatorType.Directional,
                Trigger = SkillTrigger2,
                Effects = new List<IAbilityEffect>
                {
                    FloorVfx("ExplosionNovaGreen", EffectOrigin.Caster, 0.7f, 2f),
                    FloorVfx("LeafExplosion", EffectOrigin.Caster, 1.1f, 2f),
                    new BrambleWaveEffect
                    {
                        WavePrefab = BuildBrambleWavePrefab(),
                        Range = range,
                        Spacing = BrambleScale,
                        HitRadius = BrambleScale * 0.5f,
                        RootStatus = root,
                        HitEffects = new List<IAbilityEffect>
                        {
                            FloorVfx("GibletExplodeDirt", EffectOrigin.Point, 0.9f, 2f),
                            FloorVfx("LeafExplosion", EffectOrigin.Point, 0.9f, 2f),
                            Damage(40f, 0.8f)
                        },
                        FirstHitCasterEffects = new List<IAbilityEffect>
                        {
                            new ApplyStatusEffect { Status = BuildBrambleHasteStatus(), ApplyToCaster = true }
                        }
                    }
                }
            });
        }

        private static StatusDefinitionSO BuildBrambleHasteStatus()
        {
            StatusDefinitionSO haste = CreateStatus("Status_BrambleHaste", "Thần Tốc", GameElement.Wood, 2f, ControlFlags.None);
            haste.IsBuff = true;
            haste.StatBuffsFade = true;
            haste.StatBuffs = new List<StatBuff> { new StatBuff(StatType.Speed, 0.5f, StatModType.PercentAdd) };
            EditorUtility.SetDirty(haste);
            return haste;
        }

        /// <summary>
        /// Tô lại vòng gai cho cùng tông với hero Mộc. Model gốc chỉ có hai ô màu phẳng nên UV được xếp lại sang bảng màu
        /// T_SkillPalette: thân gỗ vàng, dây phụ xanh olive, lá xanh chanh. Mặt ngoài vòng sáng, mặt trong tối.
        /// Hình dáng, xương và trọng số giữ nguyên.
        /// </summary>
        private static Mesh BuildPaintedBrambleMesh(Mesh source)
        {
            const int smallLeafMaxTriangles = 40;
            const int leafMaxTriangles = 200;
            const float ringSpacing = 1f;

            Vector3[] vertices = source.vertices;
            Vector3[] normals = source.normals;
            Vector2[] sourceUv = source.uv;
            int[] triangles = source.triangles;
            int[] island = FindIslands(vertices, triangles, out Dictionary<int, int> triangleCounts);

            Bounds bounds = source.bounds;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                // Trục lăn là X, mỗi vòng cách nhau một mét.
                var center = new Vector3(Mathf.Round(vertices[i].x / ringSpacing) * ringSpacing, bounds.center.y, bounds.center.z);
                Vector3 radial = Vector3.ProjectOnPlane(vertices[i] - center, Vector3.right);
                float facing = Vector3.Dot(normals[i], radial.normalized);
                float distance = Mathf.InverseLerp(0.2f, 0.58f, radial.magnitude);

                int count = triangleCounts[island[i]];
                bool isGreenPart = sourceUv[i].x < 0.5f;
                int column;
                float shade;
                if (!isGreenPart)
                {
                    column = PaletteBark;
                    shade = 0.45f + 0.34f * facing + 0.1f * Mathf.Sin(vertices[i].y * 23f + vertices[i].z * 17f);
                }
                else if (count <= smallLeafMaxTriangles)
                {
                    column = PaletteLeaf;
                    shade = 0.55f + 0.4f * distance;
                }
                else if (count <= leafMaxTriangles)
                {
                    column = PaletteLeaf;
                    shade = 0.58f + 0.2f * facing;
                }
                else
                {
                    column = PaletteLeaf;
                    shade = 0.16f + 0.22f * facing;
                }
                uv[i] = new Vector2((column + 0.5f) / PaletteColumns, Mathf.Clamp(shade, 0.03f, 0.97f));
            }

            EnsureFolder(SkillVfxFolder);
            string path = $"{SkillVfxFolder}/BrambleRing_Painted.asset";
            var painted = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (painted == null)
            {
                painted = Object.Instantiate(source);
                painted.name = "BrambleRing_Painted";
                painted.uv = uv;
                AssetDatabase.CreateAsset(painted, path);
                return painted;
            }

            EditorUtility.CopySerialized(source, painted);
            painted.name = "BrambleRing_Painted";
            painted.uv = uv;
            EditorUtility.SetDirty(painted);
            return painted;
        }

        /// <summary>Nhóm các đỉnh nối liền nhau thành từng khối (một gai, một lá, một dây) và đếm số tam giác mỗi khối.</summary>
        private static int[] FindIslands(Vector3[] vertices, int[] triangles, out Dictionary<int, int> triangleCounts)
        {
            var parent = new int[vertices.Length];
            var firstAt = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3Int key = Vector3Int.RoundToInt(vertices[i] * 20000f);
                if (!firstAt.TryGetValue(key, out int first)) firstAt[key] = first = i;
                parent[i] = first;
            }

            int Find(int i)
            {
                while (parent[i] != i) i = parent[i] = parent[parent[i]];
                return i;
            }

            for (int t = 0; t < triangles.Length; t += 3)
            {
                parent[Find(triangles[t + 1])] = Find(triangles[t]);
                parent[Find(triangles[t + 2])] = Find(triangles[t]);
            }

            triangleCounts = new Dictionary<int, int>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int root = Find(triangles[t]);
                triangleCounts.TryGetValue(root, out int count);
                triangleCounts[root] = count + 1;
            }

            var island = new int[vertices.Length];
            for (int i = 0; i < island.Length; i++)
            {
                island[i] = Find(i);
                if (!triangleCounts.ContainsKey(island[i])) triangleCounts[island[i]] = 0;
            }
            return island;
        }

        private static BrambleWave BuildBrambleWavePrefab()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BrambleModelPath);
            var waveObject = new GameObject("BrambleWave");
            var wave = waveObject.AddComponent<BrambleWave>();

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, waveObject.transform);
            visual.transform.localScale = Vector3.one * BrambleScale;

            // Xương do BrambleWave điều khiển để vòng lăn khớp tốc độ, Animator sẽ ghi đè nên phải tắt.
            if (visual.TryGetComponent(out Animator animator)) animator.enabled = false;

            // Các vòng tách xa nhau khi dừng riêng, bounds gốc của model không còn đúng.
            var skin = visual.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.updateWhenOffscreen = true;
            skin.sharedMesh = BuildPaintedBrambleMesh(skin.sharedMesh);
            skin.sharedMaterial = PaletteMaterial();

            Transform[] all = visual.GetComponentsInChildren<Transform>(true);
            var serialized = new SerializedObject(wave);
            SerializedProperty bones = serialized.FindProperty("brambleBones");
            bones.arraySize = BrambleBones.Length;
            for (int i = 0; i < BrambleBones.Length; i++)
            {
                bones.GetArrayElementAtIndex(i).objectReferenceValue = all.First(bone => bone.name == BrambleBones[i]);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab<BrambleWave>(waveObject, BramblePrefabPath);
        }
    }
}
