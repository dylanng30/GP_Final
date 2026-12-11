using System.Collections.Generic;
using Game.Combat;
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
    /// Bộ skill của Kim ở dạng Cự Nhân Thép. Khi Ultimate bật Status_TitanForm, HeroFormSwitcher đổi model
    /// và thay Skill1, Skill2 bằng hai skill dưới đây. Menu riêng để dựng lại mà không chạy toàn bộ Build.
    /// Menu: Tools > Combat > Build Titan Kit
    /// </summary>
    public static partial class CombatContentBuilder
    {
        private const string MetalHeroPrefabPath = "Assets/_Project/02_Prefabs/Hero/Hero_Mental_000.prefab";
        private const string TitanAegisVfxPath = "Assets/_Project/02_Prefabs/Combat/VFX_TitanAegis.prefab";

        [MenuItem("Tools/Combat/Build Titan Kit")]
        public static void BuildTitanKitMenu()
        {
            var titanForm = AssetDatabase.LoadAssetAtPath<StatusDefinitionSO>($"{StatusFolder}/Status_TitanForm.asset");
            var armorBreak = AssetDatabase.LoadAssetAtPath<StatusDefinitionSO>($"{StatusFolder}/Status_ArmorBreak.asset");

            // Dạng Cự Nhân là buff: thanh tẩy của đồng minh (Thủy Triều Hồi Sinh) không được xóa nó.
            titanForm.IsBuff = true;
            EditorUtility.SetDirty(titanForm);

            AbilitySO[] kit = BuildTitanKit(armorBreak);
            AssignTitanOverrides(titanForm, kit);

            AssetDatabase.SaveAssets();
            Debug.Log("[Content] Đã dựng bộ skill Cự Nhân Thép.");
        }

        private static AbilitySO[] BuildTitanKit(StatusDefinitionSO armorBreak)
        {
            StatusDefinitionSO aegis = BuildTitanAegisStatus();

            // Clip Metal_2_Skill1 giơ tay tới khoảng 0,58 s rồi giữ: kích hoạt giáp ngay lúc thế tay xong.
            AbilitySO skill1 = CreateAbility(new AbilitySpec
            {
                AssetName = "Titan_Skill1_SteelAegis",
                DisplayName = "Giáp Thép Cự Nhân",
                Description = "Phủ lên thân một lớp giáp ảo màu cam: tăng mạnh phòng thủ và tạo khiên hấp thụ sát thương.",
                Element = GameElement.Metal,
                Cooldown = 12f,
                CastDuration = 0.55f,
                Indicator = SkillIndicatorType.None,
                Trigger = SkillTrigger1,
                Effects = new List<IAbilityEffect>
                {
                    GroundVfx("ExplosionNovaFire", EffectOrigin.Caster, 0.8f, 2f),
                    new VfxCueEffect
                    {
                        Prefab = LoadVfx("StarlineExplosionOrange"),
                        Origin = EffectOrigin.Caster,
                        Offset = Vector3.up * 1.2f,
                        Scale = 1.0f,
                        Lifetime = 2f
                    },
                    new ApplyStatusEffect { Status = aegis, ApplyToCaster = true },
                    new ShieldEffect { ShieldAmount = 250f, MaxHealthRatio = 0.1f, Duration = aegis.Duration, ShieldSelf = true }
                }
            });
            skill1.CastVfxPrefab = LoadVfx("MagicChargeYellow");
            skill1.CastVfxScale = 0.7f;
            skill1.CastVfxLifetime = 0f;

            // Clip Metal_2_Skill2: nhún tới ~0,3 s, bật lên, chạm đất ở frame 22 (~0,9 s).
            // Effect kích hoạt lúc cất nhảy (0,3 s), bay 0,6 s nên đáp khớp lúc animation đập xuống.
            AbilitySO skill2 = CreateAbility(new AbilitySpec
            {
                AssetName = "Titan_Skill2_QuakeSlam",
                DisplayName = "Địa Chấn Cự Quyền",
                Description = "Nhảy vọt tới vùng chỉ định rồi đập xuống đất, gây sát thương, phá giáp và hất lùi kẻ địch xung quanh.",
                Element = GameElement.Metal,
                Cooldown = 8f,
                Range = 6f,
                Radius = 4f,
                CastDuration = 0.3f,
                Indicator = SkillIndicatorType.AreaTarget,
                Trigger = SkillTrigger2,
                Effects = new List<IAbilityEffect>
                {
                    new LeapSlamEffect
                    {
                        MaxDistance = 6f,
                        StopShortOfTarget = 1f,
                        LeapDuration = 0.6f,
                        LeapHeight = 1.5f,
                        RecoveryLock = 0.3f,
                        LandingShake = 0.35f,
                        TakeoffEffects = new List<IAbilityEffect>
                        {
                            GroundVfx("DustDirtyPoof", EffectOrigin.Caster, 1.3f, 2f)
                        },
                        LandingEffects = new List<IAbilityEffect>
                        {
                            GroundVfx("NovaFire", EffectOrigin.Point, 0.7f, 2f),
                            GroundVfx("ExplosionNovaFire", EffectOrigin.Point, 1.1f, 2f),
                            GroundVfx("HitDustExplosion", EffectOrigin.Point, 1.6f, 2.5f),
                            GroundVfx("MetalExplosionBig", EffectOrigin.Point, 1.2f, 2.5f),
                            GroundVfx("GibletExplodeStone", EffectOrigin.Point, 1.3f, 3f),
                            GroundVfx("ExplosionDecalFire", EffectOrigin.Point, 1.4f, 4f),
                            Area(EffectOrigin.Point, 4f,
                                Damage(180f, 2.2f),
                                Status(armorBreak),
                                new DisplacementEffect { Type = DisplacementType.Knockback, Distance = 4f, Duration = 0.45f })
                        }
                    }
                }
            });
            skill2.CastAfterimage = true;

            EditorUtility.SetDirty(skill1);
            EditorUtility.SetDirty(skill2);
            return new[] { skill1, skill2 };
        }

        private static StatusDefinitionSO BuildTitanAegisStatus()
        {
            StatusDefinitionSO aegis = CreateStatus("Status_TitanAegis", "Giáp Thép", GameElement.Metal, 6f, ControlFlags.None);
            aegis.IsBuff = true;
            aegis.StatBuffs = new List<StatBuff>
            {
                new StatBuff(StatType.DEF, 0.4f, StatModType.PercentAdd)
            };

            // Lớp màu ảo: viền FresnelGlow màu cam phủ lên mesh, cộng khiên cầu Shield01 màu cam.
            aegis.RimColor = new Color(1f, 0.45f, 0.08f, 0.9f);
            aegis.LoopVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TitanAegisVfxPath);
            aegis.VfxOffset = Vector3.zero;
            aegis.LoopVfxScale = 1f;
            aegis.ApplyVfxPrefab = LoadVfx("MagicCircleSimpleYellow");
            aegis.ApplyVfxScale = 0.9f;
            aegis.RemoveVfxPrefab = LoadVfx("StarExplosionOrange");
            aegis.RemoveVfxScale = 1.2f;

            EditorUtility.SetDirty(aegis);
            return aegis;
        }

        private static IAbilityEffect GroundVfx(string prefabName, EffectOrigin origin, float scale, float lifetime)
        {
            return new VfxCueEffect
            {
                Prefab = LoadVfx(prefabName),
                Origin = origin,
                Scale = scale,
                Lifetime = lifetime,
                SnapToGround = true,
                Offset = Vector3.up * 0.05f
            };
        }

        /// <summary>Gán bộ skill vào dạng Cự Nhân trên HeroFormSwitcher của prefab Kim (Skill1, Skill2; Ultimate giữ nguyên).</summary>
        private static void AssignTitanOverrides(StatusDefinitionSO titanForm, AbilitySO[] kit)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(MetalHeroPrefabPath))
            {
                var switcher = scope.prefabContentsRoot.GetComponent<HeroFormSwitcher>();
                var serialized = new SerializedObject(switcher);
                SerializedProperty forms = serialized.FindProperty("forms");

                for (int i = 0; i < forms.arraySize; i++)
                {
                    SerializedProperty form = forms.GetArrayElementAtIndex(i);
                    if (form.FindPropertyRelative("Status").objectReferenceValue != titanForm) continue;

                    AssignList(form.FindPropertyRelative("AbilityOverrides"), kit);
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
