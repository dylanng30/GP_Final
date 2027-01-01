using System.Collections.Generic;
using System.Linq;
using Game.Combat.Abilities;
using Game.Combat.Abilities.Effects;
using Game.Combat.Domain;
using Game.Combat.Feedback;
using Game.Combat.Stats;
using Game.Data.Hero;
using Game.Gameplay.Entities;
using Game.Monster;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Combat
{
    /// <summary>
    /// Sự giận dữ của ba con dùng BossBotController: vua xương (ải 1), Magmor (ải 2) và golem lửa.
    /// Dựng VFX gắn trên model, tiếng gầm đổi pha, trạng thái cuồng nộ và skill riêng của pha 2.
    /// Skill pha 1 giữ nguyên số liệu, chỉ dựng lại phần nhìn. Chạy lại được nhiều lần.
    /// Menu: Tools > Combat > Build Boss Rage
    /// </summary>
    public static partial class CombatContentBuilder
    {
        private const string BossVfxFolder = CombatPrefabFolder + "/BossVFX";

        private static readonly Color CursedRed = new Color(1f, 0.06f, 0.025f);
        private static readonly Color LavaOrange = new Color(1f, 0.27f, 0.035f);
        private static readonly Color LavaGold = new Color(1f, 0.62f, 0.12f);

        /// <summary>Những gì khác nhau giữa các boss.</summary>
        private sealed class BossRageSpec
        {
            public string PrefabName;
            public string Key;
            public Color Color;
            public Color HotKey;
            public float HotRange;
            public float HotGlow;
            public float FlameAmount;
            public float Char = 0.5f;
            public float Glow = 1.5f;
            public float EnragedIntensity = 0.85f;
            public Vector2 Hunch = new Vector2(6f, 11f);
            public AbilitySO RageSkill;
            public List<IAbilityEffect> RoarEffects;
            public List<BossRage.Attachment> Attachments;
        }

        [MenuItem("Tools/Combat/Build Boss Rage")]
        public static void BuildBossRageMenu()
        {
            StatusDefinitionSO roar = BuildRoarStatus();
            StatusDefinitionSO rage = BuildRageStatus();

            SetUpBoss(SkeletonKing(), roar, rage);
            SetUpBoss(Magmor(), roar, rage);
            SetUpBoss(FireGolem(), roar, rage);

            AssetDatabase.SaveAssets();
            Debug.Log("[Content] Đã dựng trạng thái cuồng nộ cho ba boss.");
        }

        #region --- Trạng thái ---

        private static StatusDefinitionSO BuildRoarStatus()
        {
            StatusDefinitionSO status = CreateStatus("Status_BossRoar", "Gầm", GameElement.Physical, 2f, ControlFlags.CannotMove | ControlFlags.CannotAct);
            status.IsBuff = true;
            status.StatBuffs = new List<StatBuff> { new StatBuff(StatType.DamageImmunity, 1f, StatModType.Flat) };
            EditorUtility.SetDirty(status);
            return status;
        }

        private static StatusDefinitionSO BuildRageStatus()
        {
            StatusDefinitionSO status = CreateStatus("Status_BossRage", "Cuồng Nộ", GameElement.Physical, 99999f, ControlFlags.None);
            status.IsBuff = true;
            status.ScaleMultiplier = 1.12f;
            status.ScaleTweenDuration = 0.5f;
            status.StatBuffs = new List<StatBuff>
            {
                new StatBuff(StatType.ATK, 0.2f, StatModType.PercentAdd),
                new StatBuff(StatType.Speed, 0.25f, StatModType.PercentAdd)
            };
            EditorUtility.SetDirty(status);
            return status;
        }

        #endregion

        #region --- Ải 1: vua xương ---

        private static BossRageSpec SkeletonKing()
        {
            AbilitySO slam = LoadMonsterAbility("BossS1_DualSwordSlam");
            List<EruptingSpike> bones = BuildBoneSpikes();
            PolishSkeletonSlam(slam, bones, LavaGold, "Trail_Earth", isRaging: false);

            AbilitySO rage = CopyAbility(slam, "BossS1_DualSwordSlam_Rage", "Song Kiếm Trảm Cuồng Nộ",
                "Như Song Kiếm Trảm nhưng lao nhanh hơn. Sau cú chém, gai xương trồi lên ở sáu điểm quanh chỗ đáp.");
            PolishSkeletonSlam(rage, bones, CursedRed, "Trail_Rage", isRaging: true);
            SpeedUpLeap(rage, 8f, 0.65f, 6f);
            LeapOf(rage).LandingEffects.Add(new ScatterStrikeEffect
            {
                Count = 6,
                Distance = 5.6f,
                StrikeRadius = 1.7f,
                WarnDuration = 0.8f,
                StrikeEffects = new List<IAbilityEffect>
                {
                    new GroundEruptionEffect { Variants = bones, RingCount = 1, FirstRingRadius = 0.55f, DensityPerMeter = 1.1f, ScaleRange = new Vector2(0.95f, 1.3f), OutwardLean = 8f },
                    FloorVfx("GibletExplodeDirt", EffectOrigin.Point, 1.1f, 2f),
                    FloorVfx("NovaFireRed", EffectOrigin.Point, 0.35f, 1.5f),
                    new CameraShakeEffect { Strength = 0.12f, Radius = 12f },
                    Area(EffectOrigin.Point, 1.7f, Damage(0f, 1.3f), Knockup(1.2f))
                }
            });
            EditorUtility.SetDirty(rage);

            var eye = new Vector3(0.155f, 0.43f, 0.62f);
            return new BossRageSpec
            {
                PrefabName = "Boss_Stage1",
                Key = "SkeletonKing",
                Color = CursedRed,
                // Viền mắt đỏ vẽ sẵn trong texture sẽ tự sáng.
                HotKey = new Color(0.75f, 0.12f, 0.08f),
                HotRange = 0.3f,
                HotGlow = 4f,
                FlameAmount = 0.4f,
                Char = 0.9f,
                Glow = 1f,
                RageSkill = rage,
                RoarEffects = new List<IAbilityEffect>
                {
                    new GroundEruptionEffect { Origin = EffectOrigin.Caster, Variants = bones, RingCount = 2, FirstRingRadius = 2.4f, RingSpacing = 1.5f, DensityPerMeter = 0.6f, SpreadSpeed = 14f, ScaleRange = new Vector2(0.7f, 1.1f), OutwardLean = 16f },
                    FloorVfx(BuildBoneDebris(), EffectOrigin.Caster, 1.6f, 2.5f)
                },
                Attachments = new List<BossRage.Attachment>
                {
                    Eye(CursedRed, eye, false), Eye(CursedRed, Mirror(eye), false),
                    Eye(CursedRed, eye, true), Eye(CursedRed, Mirror(eye), true),
                    Breath("head.x", new Vector3(0f, 0.05f, 0.62f), 0.8f),
                    WhenAngry(Attach(BuildEmbers("RageEmbers_Red", CursedRed), "", Vector3.up * 0.2f, 0.8f)),
                    WhenAngry(Attach(LoadVfx("SpikyFireAdditiveRed"), "cc_sword.l", new Vector3(0f, 0.7f, 0f), 0.3f)),
                    WhenAngry(Attach(LoadVfx("SpikyFireAdditiveRed"), "cc_sword.r", new Vector3(0f, 0.7f, 0f), 0.3f)),
                    // Ngọn lửa nguyền cháy trong lồng ngực, sau các xương sườn.
                    Attach(LoadVfx("SpikyFireAdditiveRed"), "spine_02.x", new Vector3(0f, 0.05f, 0.05f), 1f),
                    Attach(BuildRageTrail("Trail_Rage", CursedRed, 0.5f), "cc_sword.l", new Vector3(0f, 0.9f, 0f), 1f, upright: false),
                    Attach(BuildRageTrail("Trail_Rage", CursedRed, 0.5f), "cc_sword.r", new Vector3(0f, 0.9f, 0f), 1f, upright: false),
                    Attach(LoadVfx("SpikyFireAdditiveRed"), "cc_sword.l", new Vector3(0f, 0.7f, 0f), 0.6f),
                    Attach(LoadVfx("SpikyFireAdditiveRed"), "cc_sword.r", new Vector3(0f, 0.7f, 0f), 0.6f),
                    Attach(BuildOrbitShards(), "", new Vector3(0f, 1.5f, 0f), 1f),
                    Attach(BuildEmbers("RageEmbers_Red", CursedRed), "", Vector3.up * 0.2f, 1f),
                    Attach(BuildRageGround("RageGround_Red", CursedRed), "", Vector3.up * 0.07f, 1f)
                }
            };
        }

        private static void PolishSkeletonSlam(AbilitySO ability, List<EruptingSpike> bones, Color color, string trailName, bool isRaging)
        {
            LeapSlamEffect leap = LeapOf(ability);
            var blade = new Vector3(0f, 0.55f, 0f);
            GameObject trail = isRaging ? BuildRageTrail(trailName, color, 0.9f) : Trail(trailName, GameElement.Earth, 0.9f);
            float airTime = leap.LeapDuration + 0.35f;

            leap.TakeoffEffects = new List<IAbilityEffect>
            {
                FlatVfx("HitDustExplosion", Vector3.zero, 1.8f, 2f),
                FlatVfx("GibletExplodeDirt", Vector3.zero, 1.4f, 2f),
                BoneVfx(trail, "cc_sword.l", blade, 1f, airTime),
                BoneVfx(trail, "cc_sword.r", blade, 1f, airTime)
            };

            RemoveVisuals(leap.LandingEffects);
            SetShockwave(leap.LandingEffects, isRaging ? "Shockwave_Rage" : "Shockwave_Earth", color);
            string spark = isRaging ? "SwordHitRedCritical" : "SwordHitYellowCritical";
            leap.LandingEffects.AddRange(new[]
            {
                new GroundEruptionEffect { Variants = bones, RingCount = 2, FirstRingRadius = 2.1f, RingSpacing = 1.3f, DensityPerMeter = 0.62f, SpreadSpeed = 15f, ScaleRange = new Vector2(0.6f, 1f), OuterScale = 0.75f, OutwardLean = 20f },
                FlatVfx(spark, new Vector3(0.8f, 0.3f, 0.6f), 2.4f, 1.5f),
                FlatVfx(spark, new Vector3(-0.8f, 0.3f, 0.6f), 2.4f, 1.5f),
                FlatVfx("HitDustExplosion", new Vector3(0f, 0f, 0.6f), 2.6f, 2f),
                FloorVfx(BuildBoneDebris(), EffectOrigin.Point, 1.2f, 2.5f),
                new CameraShakeEffect { Strength = isRaging ? 0.45f : 0.35f, Radius = 16f }
            });
            EditorUtility.SetDirty(ability);
        }

        #endregion

        #region --- Ải 2: Magmor ---

        private static BossRageSpec Magmor()
        {
            AbilitySO slam = LoadMonsterAbility("BossS2_JumpSlam");
            List<EruptingSpike> lavaRocks = BuildLavaRocks();
            PolishMagmorSlam(slam, lavaRocks, isRaging: false);

            AbilitySO rage = CopyAbility(slam, "BossS2_JumpSlam_Rage", "Địa Ngục Dung Nham",
                "Nhảy đấm nhanh hơn. Cú đấm làm dung nham phun lên thành hai vòng quanh chỗ đáp, gây Thiêu Đốt.");
            PolishMagmorSlam(rage, lavaRocks, isRaging: true);
            SpeedUpLeap(rage, 14f, 0.85f, 8f);
            LeapOf(rage).LandingEffects.Add(new ScatterStrikeEffect
            {
                Count = 6,
                Distance = 5.4f,
                Steps = 2,
                StepSpacing = 3.4f,
                StepInterval = 0.45f,
                StrikeRadius = 1.9f,
                WarnDuration = 0.85f,
                StrikeEffects = LavaBurst(lavaRocks, 1.9f, 1.5f)
            });
            EditorUtility.SetDirty(rage);

            var eye = new Vector3(0.145f, 0.25f, 0.74f);
            return new BossRageSpec
            {
                PrefabName = "Boss_Stage2",
                Key = "Magmor",
                Color = LavaOrange,
                // Vết nứt dung nham và bộ râu vàng cam trong texture.
                HotKey = new Color(1f, 0.67f, 0.2f),
                HotRange = 0.34f,
                HotGlow = 1.5f,
                FlameAmount = 0.34f,
                RageSkill = rage,
                RoarEffects = new List<IAbilityEffect>
                {
                    new GroundEruptionEffect { Origin = EffectOrigin.Caster, Variants = lavaRocks, RingCount = 2, FirstRingRadius = 2.6f, RingSpacing = 1.5f, DensityPerMeter = 0.55f, SpreadSpeed = 14f, ScaleRange = new Vector2(0.9f, 1.5f), OutwardLean = 18f },
                    FloorVfx("NukeVerticalExplosionFire", EffectOrigin.Caster, 0.9f, 3f)
                },
                Attachments = new List<BossRage.Attachment>
                {
                    Eye(LavaGold, eye, false), Eye(LavaGold, Mirror(eye), false),
                    Eye(LavaGold, eye, true), Eye(LavaGold, Mirror(eye), true),
                    Breath("head.x", new Vector3(0f, 0.06f, 0.62f), 1f),
                    WhenAngry(Attach(BuildEmbers("RageEmbers_Fire", LavaGold), "", Vector3.up * 0.2f, 0.9f)),
                    WhenAngry(Attach(LoadVfx("ToonFireTorchRed"), "hand.l", new Vector3(0f, 0.2f, 0f), 0.6f)),
                    WhenAngry(Attach(LoadVfx("ToonFireTorchRed"), "hand.r", new Vector3(0f, 0.2f, 0f), 0.6f)),
                    Attach(LoadVfx("SoftFireABRed"), "head.x", new Vector3(0f, 0.55f, 0.05f), 2f),
                    Attach(LoadVfx("SoftFireABRed"), "shoulder.l", new Vector3(0f, 0.75f, 0.3f), 1.5f),
                    Attach(LoadVfx("SoftFireABRed"), "shoulder.r", new Vector3(0f, 0.75f, 0.3f), 1.5f),
                    Attach(LoadVfx("ToonFireTorchIntenseRed"), "hand.l", new Vector3(0f, 0.2f, 0f), 0.95f),
                    Attach(LoadVfx("ToonFireTorchIntenseRed"), "hand.r", new Vector3(0f, 0.2f, 0f), 0.95f),
                    Attach(BuildRageTrail("Trail_RageFire", LavaOrange, 0.7f), "hand.l", new Vector3(0f, 0.25f, 0f), 1f, upright: false),
                    Attach(BuildRageTrail("Trail_RageFire", LavaOrange, 0.7f), "hand.r", new Vector3(0f, 0.25f, 0f), 1f, upright: false),
                    Attach(BuildEmbers("RageEmbers_Fire", LavaGold), "", Vector3.up * 0.2f, 1.1f),
                    Attach(BuildRageGround("RageGround_Lava", LavaOrange), "", Vector3.up * 0.07f, 1.15f)
                }
            };
        }

        private static void PolishMagmorSlam(AbilitySO ability, List<EruptingSpike> lavaRocks, bool isRaging)
        {
            const string slamHand = "hand.r";
            LeapSlamEffect leap = LeapOf(ability);
            float airTime = leap.LeapDuration + 0.35f;

            leap.TakeoffEffects = new List<IAbilityEffect>
            {
                FlatVfx("HitDustExplosion", Vector3.zero, 2.4f, 2f),
                FlatVfx("ExplosionDecalFire", new Vector3(0f, 0.05f, 0f), 1.4f, 3f),
                BoneVfx(Trail("Trail_Fire", GameElement.Fire, 1f), slamHand, Vector3.zero, 1f, airTime),
                BoneVfx(LoadVfx("ToonFireTrail"), slamHand, Vector3.zero, 1.6f, airTime)
            };
            if (isRaging)
            {
                leap.TakeoffEffects.Add(BoneVfx(Trail("Trail_Fire", GameElement.Fire, 1f), "hand.l", Vector3.zero, 1f, airTime));
                leap.TakeoffEffects.Add(BoneVfx(LoadVfx("ToonFireTrail"), "hand.l", Vector3.zero, 1.6f, airTime));
            }

            RemoveVisuals(leap.LandingEffects);
            leap.LandingEffects.AddRange(new[]
            {
                new GroundEruptionEffect { Variants = lavaRocks, RingCount = 2, FirstRingRadius = 2.5f, RingSpacing = 1.5f, DensityPerMeter = 0.6f, SpreadSpeed = 15f, ScaleRange = new Vector2(0.9f, 1.5f), OuterScale = 0.75f, OutwardLean = 24f },
                FloorVfx("NukeVerticalExplosionFire", EffectOrigin.Point, isRaging ? 1.5f : 1.2f, 3f),
                FloorVfx(BuildRockDebris(), EffectOrigin.Point, 1.6f, 2.5f),
                FlatVfx("ExplosionDecalFire", new Vector3(0f, 0.05f, 1.6f), 2.8f, 5f),
                FlatVfx("HitDustExplosion", new Vector3(0f, 0f, 1.6f), 3f, 2f),
                LingeringFloorVfx("FireFieldIntenseRed", EffectOrigin.Point, isRaging ? 2.2f : 1.5f, isRaging ? 3.2f : 2f, 0.9f),
                new CameraShakeEffect { Strength = isRaging ? 0.6f : 0.5f, Radius = 20f }
            });
            EditorUtility.SetDirty(ability);
        }

        private static List<IAbilityEffect> LavaBurst(List<EruptingSpike> lavaRocks, float radius, float attackRatio)
        {
            return new List<IAbilityEffect>
            {
                new GroundEruptionEffect { Variants = lavaRocks, RingCount = 1, FirstRingRadius = radius * 0.45f, DensityPerMeter = 0.9f, ScaleRange = new Vector2(0.7f, 1.1f), OutwardLean = 26f },
                FloorVfx("NukeVerticalExplosionFire", EffectOrigin.Point, 0.55f, 2.5f),
                FloorVfx("ExplosionDecalFire", EffectOrigin.Point, 1.2f, 3f),
                LingeringFloorVfx("FireFieldRed", EffectOrigin.Point, 1f, 1.8f, 0.8f),
                new CameraShakeEffect { Strength = 0.14f, Radius = 12f },
                Area(EffectOrigin.Point, radius, Damage(0f, attackRatio), Status(LoadStatus("Status_Burn")))
            };
        }

        #endregion

        #region --- Golem lửa ---

        private static BossRageSpec FireGolem()
        {
            AbilitySO smash = LoadMonsterAbility("EliteS2_DoubleFistSmash");
            List<EruptingSpike> lavaRocks = BuildLavaRocks();
            PolishGolemSmash(smash, isRaging: false);

            AbilitySO rage = CopyAbility(smash, "EliteS2_DoubleFistSmash_Rage", "Song Quyền Hỏa Mạch",
                "Đấm hai tay về trước nhanh hơn, ba mạch lửa phun nối tiếp lan ra xa theo hình nan quạt, gây Thiêu Đốt.");
            PolishGolemSmash(rage, isRaging: true);
            rage.AnimationSpeed = 1.25f;
            rage.TotalCastDuration = smash.TotalCastDuration / rage.AnimationSpeed;
            rage.Cooldown = 7f;
            rage.Effects.Add(new ScatterStrikeEffect
            {
                Shape = ScatterStrikeEffect.Pattern.Fan,
                Count = 3,
                FanAngle = 64f,
                Distance = 6.2f,
                Steps = 3,
                StepSpacing = 2.5f,
                StepInterval = 0.22f,
                StrikeRadius = 1.5f,
                WarnDuration = 0.65f,
                StrikeEffects = LavaBurst(lavaRocks, 1.5f, 1.2f)
            });
            EditorUtility.SetDirty(rage);

            var eye = new Vector3(0.195f, 0.03f, 0.66f);
            return new BossRageSpec
            {
                PrefabName = "Boss_Fire",
                Key = "FireGolem",
                Color = LavaOrange,
                HotKey = new Color(1f, 0.5f, 0.1f),
                HotRange = 0.45f,
                HotGlow = 1.1f,
                FlameAmount = 0.3f,
                Hunch = new Vector2(4f, 9f),
                RageSkill = rage,
                RoarEffects = new List<IAbilityEffect>
                {
                    FloorVfx("NukeVerticalExplosionFire", EffectOrigin.Caster, 1f, 3f),
                    FloorVfx("NovaFireRed", EffectOrigin.Caster, 1f, 2f)
                },
                Attachments = new List<BossRage.Attachment>
                {
                    Eye(LavaGold, eye, false), Eye(LavaGold, Mirror(eye), false),
                    Eye(LavaGold, eye, true), Eye(LavaGold, Mirror(eye), true),
                    Breath("head.x", new Vector3(0f, -0.1f, 0.45f), 0.9f),
                    WhenAngry(Attach(BuildEmbers("RageEmbers_Fire", LavaGold), "", Vector3.up * 0.2f, 1f)),
                    WhenAngry(Attach(LoadVfx("ToonFireTorchRed"), "hand.l", new Vector3(0f, 0.3f, 0f), 0.8f)),
                    WhenAngry(Attach(LoadVfx("ToonFireTorchRed"), "hand.r", new Vector3(0f, 0.3f, 0f), 0.8f)),
                    Attach(LoadVfx("SoftFireABRed"), "neck.x", new Vector3(0f, -0.1f, -0.55f), 3f),
                    Attach(LoadVfx("SoftFireABRed"), "arm_stretch.l", new Vector3(0f, -0.3f, 0f), 2f),
                    Attach(LoadVfx("SoftFireABRed"), "arm_stretch.r", new Vector3(0f, -0.3f, 0f), 2f),
                    Attach(LoadVfx("ToonFireTorchIntenseRed"), "hand.l", new Vector3(0f, 0.3f, 0f), 1.3f),
                    Attach(LoadVfx("ToonFireTorchIntenseRed"), "hand.r", new Vector3(0f, 0.3f, 0f), 1.3f),
                    Attach(BuildRageTrail("Trail_RageFire", LavaOrange, 0.7f), "hand.l", new Vector3(0f, 0.5f, 0f), 1.4f, upright: false),
                    Attach(BuildRageTrail("Trail_RageFire", LavaOrange, 0.7f), "hand.r", new Vector3(0f, 0.5f, 0f), 1.4f, upright: false),
                    Attach(BuildEmbers("RageEmbers_Fire", LavaGold), "", Vector3.up * 0.2f, 1.2f),
                    Attach(BuildRageGround("RageGround_Lava", LavaOrange), "", Vector3.up * 0.07f, 1.1f)
                }
            };
        }

        private static void PolishGolemSmash(AbilitySO ability, bool isRaging)
        {
            float power = isRaging ? 1.25f : 1f;
            RemoveVisuals(ability.Effects);
            ability.Effects.AddRange(new[]
            {
                FloorAhead("NukeVerticalExplosionFire", 3f, 0.8f * power, 3f),
                FrontVfx("EnergyNovaMuzzleFire", new Vector3(0f, 1.9f, 2.6f), 3f * power, 1.5f),
                FrontVfx("ExplosionFireballSharpFire", new Vector3(0f, 1.7f, 3f), 2f * power, 2f),
                FlatVfx("ExplosionDecalFire", new Vector3(0f, 0.05f, 3f), 2.4f * power, 4f),
                FlatVfx("HitDustExplosion", new Vector3(0f, 0f, 3f), 2.2f, 2f),
                new CameraShakeEffect { Strength = 0.3f * power, Radius = 15f }
            });
            EditorUtility.SetDirty(ability);
        }

        private static VfxCueEffect FloorAhead(string prefabName, float forward, float scale, float lifetime)
        {
            VfxCueEffect cue = FloorVfx(prefabName, EffectOrigin.Caster, scale, lifetime);
            cue.LocalOffset = new Vector3(0f, 0f, forward);
            return cue;
        }

        #endregion

        #region --- Gắn vào prefab ---

        private static void SetUpBoss(BossRageSpec spec, StatusDefinitionSO roar, StatusDefinitionSO rage)
        {
            AbilitySO roarAbility = BuildRoarAbility(spec);
            Material overlay = BuildOverlay(spec);

            using (var scope = new PrefabUtility.EditPrefabContentsScope($"{MonsterPrefabFolder}/{spec.PrefabName}.prefab"))
            {
                GameObject root = scope.prefabContentsRoot;
                if (!root.TryGetComponent(out BossRage component)) component = root.AddComponent<BossRage>();

                var serialized = new SerializedObject(component);
                serialized.FindProperty("overlayMaterial").objectReferenceValue = overlay;
                serialized.FindProperty("angryIntensity").floatValue = 0.5f;
                serialized.FindProperty("enragedIntensity").floatValue = spec.EnragedIntensity;
                serialized.FindProperty("hunch").vector2Value = spec.Hunch;
                serialized.FindProperty("roarStatus").objectReferenceValue = roar;
                serialized.FindProperty("rageStatus").objectReferenceValue = rage;
                serialized.FindProperty("enrageRoar").objectReferenceValue = roarAbility;
                AssignList(serialized.FindProperty("rageAbilities"), new[] { spec.RageSkill });

                SerializedProperty list = serialized.FindProperty("attachments");
                list.arraySize = spec.Attachments.Count;
                for (int i = 0; i < spec.Attachments.Count; i++)
                {
                    BossRage.Attachment source = spec.Attachments[i];
                    SerializedProperty target = list.GetArrayElementAtIndex(i);
                    target.FindPropertyRelative("Prefab").objectReferenceValue = source.Prefab;
                    target.FindPropertyRelative("Bone").stringValue = source.Bone;
                    target.FindPropertyRelative("Offset").vector3Value = source.Offset;
                    target.FindPropertyRelative("Scale").floatValue = source.Scale;
                    target.FindPropertyRelative("From").enumValueIndex = (int)source.From;
                    target.FindPropertyRelative("To").enumValueIndex = (int)source.To;
                    target.FindPropertyRelative("Upright").boolValue = source.Upright;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>Gầm đổi pha: lấy hơi hút lửa vào, rồi bung sóng xung kích đẩy hero ra xa.</summary>
        private static AbilitySO BuildRoarAbility(BossRageSpec spec)
        {
            var effects = new List<IAbilityEffect>(spec.RoarEffects)
            {
                new ShockwaveVisualEffect { VisualPrefab = ShockwaveColored($"Shockwave_Roar_{spec.Key}", spec.Color), Range = 8f, ArcAngle = 360f, Speed = 15f },
                FloorVfx("HitDustExplosion", EffectOrigin.Caster, 3.2f, 2f),
                new CameraShakeEffect { Strength = 0.6f, Radius = 30f },
                Area(EffectOrigin.Caster, 7f, Knockback(3.5f))
            };

            return CreateAbility(new AbilitySpec
            {
                Folder = MonsterKitFolder,
                AssetName = $"Boss_Roar_{spec.Key}",
                DisplayName = "Tiếng Gầm Cuồng Nộ",
                Description = "Boss xuống dưới nửa máu thì gầm lên, đẩy lùi mọi kẻ địch ở gần và chuyển sang trạng thái cuồng nộ.",
                Element = GameElement.Physical,
                Range = 7f,
                Radius = 7f,
                Trigger = string.Empty,
                Indicator = SkillIndicatorType.None,
                CastEffects = new List<IAbilityEffect>
                {
                    FacingVfx("MagicChargeYellow", EffectOrigin.Caster, new Vector3(0f, 2f, 0f), 2f, 0.7f),
                    FloorVfx("DustDirtyPoof", EffectOrigin.Caster, 2.4f, 1.5f)
                },
                Effects = effects
            });
        }

        private static Material BuildOverlay(BossRageSpec spec)
        {
            Material material = ShaderMaterial($"Mat_RageOverlay_{spec.Key}", "Game/Feedback/RageOverlay");
            Color color = spec.Color;
            material.SetColor("_HotKey", spec.HotKey);
            material.SetFloat("_HotRange", spec.HotRange);
            material.SetColor("_HotColor", new Color(spec.HotGlow, spec.HotGlow * 0.85f, spec.HotGlow * 0.6f));
            material.SetColor("_FlameColor", color * spec.Glow);
            material.SetFloat("_Char", spec.Char);
            material.SetFloat("_FlameScale", 3.4f);
            material.SetFloat("_FlameAmount", spec.FlameAmount);
            material.SetColor("_RimColor", color * spec.Glow);
            EditorUtility.SetDirty(material);
            return material;
        }

        #endregion

        #region --- Skill ---

        private static AbilitySO LoadMonsterAbility(string assetName) =>
            AssetDatabase.LoadAssetAtPath<AbilitySO>($"{MonsterKitFolder}/{assetName}.asset");

        private static LeapSlamEffect LeapOf(AbilitySO ability) => ability.Effects.OfType<LeapSlamEffect>().First();

        /// <summary>Chép toàn bộ số liệu của skill pha 1 rồi chỉ sửa phần khác đi. Asset đã có thì ghi đè để giữ GUID.</summary>
        private static AbilitySO CopyAbility(AbilitySO source, string assetName, string displayName, string description)
        {
            string path = $"{MonsterKitFolder}/{assetName}.asset";
            var copy = AssetDatabase.LoadAssetAtPath<AbilitySO>(path);
            if (copy == null)
            {
                copy = Object.Instantiate(source);
                AssetDatabase.CreateAsset(copy, path);
            }
            else
            {
                EditorUtility.CopySerialized(source, copy);
            }

            copy.name = assetName;
            copy.AbilityID = assetName;
            copy.AbilityName = displayName;
            copy.Description = description;
            EditorUtility.SetDirty(copy);
            return copy;
        }

        /// <summary>Rút ngắn pha nhún. takeoffFrame là khung hình rời đất trong clip skill.</summary>
        private static void SpeedUpLeap(AbilitySO ability, float takeoffFrame, float windupSpeed, float cooldown)
        {
            ability.AnimationSpeed = windupSpeed;
            ability.TotalCastDuration = takeoffFrame / ClipFps / windupSpeed;
            ability.Cooldown = cooldown;
        }

        private static void SetShockwave(List<IAbilityEffect> effects, string prefabName, Color color)
        {
            foreach (ShockwaveVisualEffect wave in effects.OfType<ShockwaveVisualEffect>()) wave.VisualPrefab = ShockwaveColored(prefabName, color);
        }

        private static ConeWaveVisual ShockwaveColored(string prefabName, Color color)
        {
            string path = $"{MonsterVfxFolder}/{prefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                AssetDatabase.CopyAsset($"{MonsterVfxFolder}/Shockwave_Earth.prefab", path);
            }

            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                var visual = new SerializedObject(scope.prefabContentsRoot.GetComponent<ConeWaveVisual>());
                visual.FindProperty("edgeColor").colorValue = Color.Lerp(color, Color.white, 0.5f);
                visual.FindProperty("bodyColor").colorValue = new Color(color.r, color.g, color.b, 0.5f);
                visual.FindProperty("tailColor").colorValue = new Color(color.r, color.g, color.b, 0f);
                visual.ApplyModifiedPropertiesWithoutUndo();
            }
            return AssetDatabase.LoadAssetAtPath<ConeWaveVisual>(path);
        }

        #endregion

        #region --- Prefab VFX ---

        private static Vector3 Mirror(Vector3 offset) => new Vector3(-offset.x, offset.y, offset.z);

        private static BossRage.Attachment Attach(GameObject prefab, string bone, Vector3 offset, float scale, bool upright = true)
        {
            return new BossRage.Attachment
            {
                Prefab = prefab, Bone = bone, Offset = offset, Scale = scale,
                From = BossMood.Enraged, To = BossMood.Enraged, Upright = upright
            };
        }

        /// <summary>Chỉ hiện ở mức giận, lên cuồng nộ thì bản lớn hơn thay vào.</summary>
        private static BossRage.Attachment WhenAngry(BossRage.Attachment attachment)
        {
            attachment.From = BossMood.Angry;
            attachment.To = BossMood.Angry;
            return attachment;
        }

        private static BossRage.Attachment Eye(Color color, Vector3 offset, bool isRaging)
        {
            string colorName = color == CursedRed ? "Red" : "Gold";
            BossRage.Attachment eye = Attach(BuildEye($"BossEye_{colorName}{(isRaging ? "_Rage" : "")}", color, isRaging), "head.x", offset, 1f);
            return isRaging ? eye : WhenAngry(eye);
        }

        private static BossRage.Attachment Breath(string bone, Vector3 offset, float scale)
        {
            BossRage.Attachment breath = Attach(BuildBreath(), bone, offset, scale);
            breath.From = BossMood.Angry;
            return breath;
        }

        /// <summary>Đốm sáng trong hốc mắt. Bản cuồng nộ cháy thành lửa và kéo vệt sáng theo mỗi cú lắc đầu.</summary>
        private static GameObject BuildEye(string prefabName, Color color, bool isRaging)
        {
            var root = new GameObject(prefabName);
            ParticleSystem glow = AddParticles(root.transform, "Glow", "glow2_ADD", 12f, 0.35f, isRaging ? 0.62f : 0.36f, color, ParticleSystemSimulationSpace.Local);
            FadeInOut(glow);
            ParticleSystem core = AddParticles(root.transform, "Core", "glow2_ADD", 12f, 0.3f, isRaging ? 0.24f : 0.16f, Color.Lerp(color, Color.white, 0.75f), ParticleSystemSimulationSpace.Local);
            FadeInOut(core);

            if (isRaging)
            {
                ParticleSystem flame = AddParticles(root.transform, "Flame", "glow2_ADD", 34f, 0.42f, 0.24f, color, ParticleSystemSimulationSpace.World);
                ParticleSystem.MainModule main = flame.main;
                main.gravityModifier = -0.35f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
                ShrinkOverLife(flame);

                var trail = root.AddComponent<TrailRenderer>();
                StyleTrail(trail, color, 0.16f, 0.32f);
            }
            return SaveBossPrefab(root);
        }

        /// <summary>Hơi thở nặng phì ra từng nhịp từ miệng.</summary>
        private static GameObject BuildBreath()
        {
            var root = new GameObject("BossBreath");
            ParticleSystem smoke = AddParticles(root.transform, "Smoke", "cloud_2x2_soft_AB", 0f, 0.9f, 0.45f, new Color(0.25f, 0.22f, 0.22f, 0.5f), ParticleSystemSimulationSpace.World);
            ParticleSystem.MainModule main = smoke.main;
            main.duration = 1.3f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.gravityModifier = -0.06f;
            ParticleSystem.EmissionModule emission = smoke.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 3, 4, 3, 0.07f) });
            ParticleSystem.ShapeModule shape = smoke.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.08f;
            ParticleSystem.TextureSheetAnimationModule sheet = smoke.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            ParticleSystem.SizeOverLifetimeModule size = smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1.5f));
            FadeInOut(smoke);
            return SaveBossPrefab(root);
        }

        private static GameObject BuildEmbers(string prefabName, Color color)
        {
            var root = new GameObject(prefabName);
            ParticleSystem embers = AddParticles(root.transform, "Embers", "circle_AB", 26f, 1.7f, 0.1f, color, ParticleSystemSimulationSpace.World);
            ParticleSystem.MainModule main = embers.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.5f));
            main.gravityModifier = -0.12f;
            ParticleSystem.ShapeModule shape = embers.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.7f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            ParticleSystem.VelocityOverLifetimeModule velocity = embers.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.8f, 2f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            ShrinkOverLife(embers);
            return SaveBossPrefab(root);
        }

        private static GameObject BuildRageGround(string prefabName, Color color)
        {
            GameObject root = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(root.GetComponent<Collider>());
            root.name = prefabName;
            root.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            root.transform.localScale = Vector3.one * 7.5f;

            Material material = ShaderMaterial($"Mat_{prefabName}", "Game/SkillVFX/RageGround");
            material.SetColor("_CrackColor", color * 2f);
            EditorUtility.SetDirty(material);
            var surface = root.GetComponent<MeshRenderer>();
            surface.sharedMaterial = material;
            DisableShadows(surface);

            var fade = new SerializedObject(root.AddComponent<GroundSurfaceVisual>());
            fade.FindProperty("surface").objectReferenceValue = surface;
            fade.FindProperty("fadeInDuration").floatValue = 0.5f;
            fade.ApplyModifiedPropertiesWithoutUndo();
            return SaveBossPrefab(root);
        }

        /// <summary>Mảnh xương bị lời nguyền nhấc lên bay vòng quanh vua xương.</summary>
        private static GameObject BuildOrbitShards()
        {
            var root = new GameObject("BoneOrbit");
            const int count = 7;
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                Transform shard = AddSkillMesh(root.transform, "BoneShard", PaletteMaterial());
                shard.name = $"Shard_{i}";
                shard.localPosition = new Vector3(Mathf.Cos(angle) * 1.9f, (i % 3 - 1) * 0.55f, Mathf.Sin(angle) * 1.9f);
                shard.localRotation = Quaternion.Euler(i * 47f, i * 83f, i * 31f);
                shard.localScale = Vector3.one * (0.34f + 0.07f * (i % 3));
                DisableShadows(shard.GetComponent<Renderer>());
                SetSpin(shard.gameObject, new Vector3(70f, 40f + i * 15f, 20f));
            }
            // Boss xoay người thì vòng xương không được xoay giật theo, nên gốc tự quay đều.
            var pivot = new GameObject("BoneOrbitRoot");
            root.transform.SetParent(pivot.transform, false);
            SetSpin(root, new Vector3(0f, 95f, 0f));
            pivot.name = "BoneOrbit";
            root.name = "Pivot";
            return SaveBossPrefab(pivot);
        }

        private static void SetSpin(GameObject target, Vector3 degreesPerSecond)
        {
            var spin = new SerializedObject(target.AddComponent<Spin>());
            spin.FindProperty("degreesPerSecond").vector3Value = degreesPerSecond;
            spin.ApplyModifiedPropertiesWithoutUndo();
        }

        private static List<EruptingSpike> BuildBoneSpikes()
        {
            GameObject debris = BuildBoneDebris();
            float[] heights = { 2f, 1.6f };
            var spikes = new List<EruptingSpike>();
            for (int i = 0; i < heights.Length; i++)
            {
                spikes.Add(BuildSpikePrefab($"BoneSpike_{i}", heights[i], spike =>
                {
                    spike.FindProperty("ending").enumValueIndex = 1;
                    spike.FindProperty("riseDuration").floatValue = 0.13f;
                    spike.FindProperty("overshoot").floatValue = 1.9f;
                    spike.FindProperty("holdDuration").floatValue = 0.65f;
                    spike.FindProperty("endDuration").floatValue = 0.35f;
                    spike.FindProperty("crackShake").floatValue = 0.04f;
                    spike.FindProperty("shatterVfx").objectReferenceValue = debris;
                    spike.FindProperty("shatterVfxScale").floatValue = 0.5f;
                }));
            }
            return spikes;
        }

        /// <summary>Đá núi lửa sẫm màu, dùng lại mesh mảnh đá của Thổ với tông khác.</summary>
        private static List<EruptingSpike> BuildLavaRocks()
        {
            Material material = ShaderMaterial("Mat_LavaRock", "Elementia/ToonLit");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SkillPalettePath));
            material.SetColor("_BaseColor", new Color(0.55f, 0.36f, 0.33f));
            material.SetColor("_RimColor", new Color(1f, 0.45f, 0.1f));
            material.SetFloat("_RimPower", 1.6f);
            material.SetFloat("_RimStrength", 1f);
            EditorUtility.SetDirty(material);

            var rocks = new List<EruptingSpike>();
            for (int i = 0; i < 2; i++)
            {
                GameObject instance = Object.Instantiate(BuildSpikePrefab($"RockShard_{i}", 0.95f, ConfigureRockShard).gameObject);
                instance.name = $"LavaShard_{i}";
                instance.GetComponent<Renderer>().sharedMaterial = material;
                rocks.Add(SaveBossPrefab(instance).GetComponent<EruptingSpike>());
            }
            return rocks;
        }

        private static GameObject BuildBoneDebris()
        {
            GameObject instance = Object.Instantiate(BuildRockDebris());
            instance.name = "BoneDebris";
            instance.GetComponent<ParticleSystemRenderer>().SetMeshes(new[] { SkillMesh("BoneShard") });
            ParticleSystem.MainModule main = instance.GetComponent<ParticleSystem>().main;
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            return SaveBossPrefab(instance);
        }

        private static GameObject BuildRageTrail(string prefabName, Color color, float width)
        {
            var root = new GameObject(prefabName);
            StyleTrail(root.AddComponent<TrailRenderer>(), color, width, 0.3f);
            return SaveBossPrefab(root);
        }

        private static void StyleTrail(TrailRenderer trail, Color color, float width, float time)
        {
            trail.sharedMaterial = Resources.Load<CombatFeedbackSO>(CombatFeedbackSO.ResourcePath).TrailMaterial;
            trail.time = time;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = AnimationCurve.EaseInOut(0f, width, 1f, 0.02f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.Lerp(color, Color.white, 0.45f), 0f), new GradientColorKey(color, 0.5f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.45f, 0.5f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
        }

        private static ParticleSystem AddParticles(
            Transform parent, string objectName, string materialName, float rate, float lifetime, float size, Color color, ParticleSystemSimulationSpace space)
        {
            var child = new GameObject(objectName);
            child.transform.SetParent(parent, false);
            var particles = child.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = particles.main;
            main.loop = true;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = size;
            main.startColor = color;
            main.simulationSpace = space;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 120;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = false;

            var particleRenderer = child.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = LoadEtfxMaterial(materialName);
            DisableShadows(particleRenderer);
            return particles;
        }

        private static Material LoadEtfxMaterial(string materialName)
        {
            string path = AssetDatabase.FindAssets($"{materialName} t:Material", new[] { "Assets/Epic Toon FX/Materials" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(candidate => System.IO.Path.GetFileNameWithoutExtension(candidate) == materialName);
            if (path == null) Debug.LogWarning($"[Content] Không tìm thấy vật liệu {materialName}");
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static void FadeInOut(ParticleSystem particles)
        {
            ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
        }

        private static void ShrinkOverLife(ParticleSystem particles)
        {
            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        }

        private static GameObject SaveBossPrefab(GameObject source)
        {
            EnsureFolder(BossVfxFolder);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(source, $"{BossVfxFolder}/{source.name}.prefab");
            Object.DestroyImmediate(source);
            return prefab;
        }

        #endregion
    }
}
