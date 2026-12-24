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
                DisplayName = "Quấn Rễ",
                Description = "Gọi năm vòng gai lăn về phía trước, càng lúc càng nhanh. Mỗi vòng dừng ở kẻ địch đầu tiên chạm phải, "
                              + "gây sát thương và trói 0,75 đến 2,25 giây, đi càng xa trói càng lâu. "
                              + "Trúng kẻ địch giúp bản thân tăng tốc chạy trong 2 giây, giảm dần.",
                Element = GameElement.Wood,
                Cooldown = 10f,
                Range = range,
                Radius = BrambleBones.Length * BrambleScale * 0.5f,
                Indicator = SkillIndicatorType.Directional,
                Trigger = SkillTrigger2,
                Effects = new List<IAbilityEffect>
                {
                    Vfx("ExplosionNovaGreen", EffectOrigin.Caster, 0.8f, 2f),
                    new BrambleWaveEffect
                    {
                        WavePrefab = BuildBrambleWavePrefab(),
                        Range = range,
                        Spacing = BrambleScale,
                        HitRadius = BrambleScale * 0.5f,
                        RootStatus = root,
                        HitEffects = new List<IAbilityEffect>
                        {
                            Vfx("MagicPillarBlastGreen", EffectOrigin.Point, 1f, 2f),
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
            visual.GetComponentInChildren<SkinnedMeshRenderer>().updateWhenOffscreen = true;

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
