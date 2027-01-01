using System.Collections.Generic;
using System.Linq;
using Game.Combat.Abilities;
using Game.Combat.Abilities.Effects;
using Game.Combat.Domain;
using Game.Data.Hero;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Combat
{
    /// <summary>
    /// Bộ skill của năm hero theo tài liệu "DATN - ELEMENTIA - DOCUMENT", mục 4.
    /// Mỗi hero đúng hai chiêu. Riêng Kim giữ bộ chiêu cũ theo yêu cầu: hai chiêu dạng nhỏ, hai chiêu dạng lớn và nút biến hình.
    /// Menu: Tools > Combat > Build Hero Skills. Chạy lại không đổi icon và âm thanh đã gán.
    /// </summary>
    public static partial class CombatContentBuilder
    {
        [MenuItem("Tools/Combat/Build Hero Skills")]
        public static void BuildHeroSkillsMenu()
        {
            BuildHeroSkills();
            BuildTransformButton();
            AssetDatabase.SaveAssets();
            Debug.Log("[Content] Đã dựng bộ skill của năm hero.");
        }

        private static void BuildHeroSkills()
        {
            PolishStatuses();

            AssignKit("Fire", PolishFireKit());
            AssignKit("Wood", BuildWoodSkill1(), BuildWoodSkill2(LoadStatus("Status_Root")));
            AssignKit("Earth", BuildEarthSkill1(), BuildEarthSkill2());
            AssignKit("Water", BuildWaterSkill1(), BuildWaterSkill2());

            AssignKit("Mental", PolishMetalKit());
        }

        private static StatusDefinitionSO LoadStatus(string assetName) =>
            AssetDatabase.LoadAssetAtPath<StatusDefinitionSO>($"{StatusFolder}/{assetName}.asset");

        private static AbilitySO LoadAbility(string assetName) =>
            AssetDatabase.LoadAssetAtPath<AbilitySO>($"{KitFolder}/{assetName}.asset");

        /// <summary>Phần nhìn của các trạng thái do skill gây ra. Chỉ chạm vào các trường liên quan, số liệu giữ nguyên.</summary>
        private static void PolishStatuses()
        {
            StatusDefinitionSO root = LoadStatus("Status_Root");
            // Tài liệu: kẻ địch bị trói không thể di chuyển hoặc tấn công.
            root.ControlFlags = ControlFlags.CannotMove | ControlFlags.CannotAct;
            root.LoopVfxPrefab = BuildRootCage();
            root.VfxOffset = Vector3.zero;
            root.LoopVfxScale = 1f;
            EditorUtility.SetDirty(root);

            StatusDefinitionSO burn = LoadStatus("Status_Burn");
            burn.LoopVfxPrefab = LoadVfx("SoftFireAdditiveRed");
            burn.VfxOffset = Vector3.up * 0.3f;
            burn.LoopVfxScale = 1.2f;
            EditorUtility.SetDirty(burn);

            StatusDefinitionSO wet = LoadStatus("Status_Wet");
            wet.LoopVfxPrefab = LoadVfx("WaterRainRipples");
            wet.VfxOffset = Vector3.up * 0.08f;
            wet.LoopVfxScale = 0.5f;
            wet.RimColor = new Color(0.25f, 0.6f, 1f, 0.55f);
            EditorUtility.SetDirty(wet);

            StatusDefinitionSO petrify = LoadStatus("Status_Petrify");
            petrify.RimColor = new Color(0.35f, 0.8f, 0.82f, 0.8f);
            petrify.RemoveVfxPrefab = BuildRockDebris();
            petrify.RemoveVfxScale = 0.5f;
            EditorUtility.SetDirty(petrify);

            StatusDefinitionSO titan = LoadStatus("Status_TitanForm");
            titan.LoopVfxScale = 0.8f;
            // Viền vàng quá đậm thì cả thân robot bị nhuộm vàng, mất màu giáp trắng cam.
            titan.RimColor = new Color(1f, 0.78f, 0.3f, 0.45f);
            EditorUtility.SetDirty(titan);
        }

        #region --- HỎA ---

        /// <summary>Hai chiêu của Hỏa đã đúng tài liệu, chỉ thêm lớp VFX còn thiếu: vệt cháy, vùng lửa còn lại và tàn tro.</summary>
        private static AbilitySO[] PolishFireKit()
        {
            AbilitySO flameShot = LoadAbility("Fire_Skill1_FlameShot");
            List<IAbilityEffect> flameHit = ((ProjectileEffect)flameShot.Effects[0]).CollisionEffects;
            flameHit.RemoveAll(effect => effect is VfxCueEffect);
            flameHit.Insert(0, FacingVfx("ExplosionFireballFire", EffectOrigin.Point, Vector3.zero, 1.1f, 2f));
            flameHit.Insert(1, FacingVfx("SparkRadialExplosionYellow", EffectOrigin.Point, Vector3.zero, 0.7f, 1.5f));
            EditorUtility.SetDirty(flameShot);

            AbilitySO inferno = LoadAbility("Fire_Skill2_InfernoBlast");
            List<IAbilityEffect> blast = ((ProjectileEffect)inferno.Effects[0]).CollisionEffects;
            blast.RemoveAll(effect => effect is VfxCueEffect || effect is CameraShakeEffect);
            blast.InsertRange(0, new IAbilityEffect[]
            {
                FacingVfx("ExplosionFireballFire", EffectOrigin.Point, Vector3.zero, 2.2f, 2.5f),
                FloorVfx("NovaFire", EffectOrigin.Point, 0.75f, 2f),
                FloorVfx("ExplosionNovaFire", EffectOrigin.Point, 1.4f, 2.5f),
                FloorVfx("ExplosionDecalFire", EffectOrigin.Point, 2f, 4f),
                LingeringFloorVfx("FireFieldIntenseRed", EffectOrigin.Point, 1.7f, 2.6f, 0.9f),
                LingeringFloorVfx("FireFliesYellow", EffectOrigin.Point, 0.8f, 3.4f, 1.6f),
                new CameraShakeEffect { Strength = 0.3f }
            });
            EditorUtility.SetDirty(inferno);

            return new[] { flameShot, inferno };
        }

        #endregion

        #region --- MỘC ---

        private static AbilitySO BuildWoodSkill1()
        {
            const float radius = 5f;

            return CreateAbility(new AbilitySpec
            {
                AssetName = "Wood_Skill1_Shockwave",
                DisplayName = "Chấn Động Thiên Nhiên",
                Description = "Dồn năng lượng Mộc xuống đất, sóng chấn động cùng rễ cây và gai gỗ lan thành vòng tròn quanh bản thân, "
                              + "gây sát thương và đẩy lùi mọi kẻ địch trong phạm vi.",
                Element = GameElement.Wood,
                Cooldown = 6f,
                Range = radius,
                Radius = radius,
                CastDuration = 0.6f,
                Indicator = SkillIndicatorType.None,
                CastVfx = "MagicChargeGreen",
                CastVfxScale = 0.8f,
                Effects = new List<IAbilityEffect>
                {
                    new GroundEruptionEffect
                    {
                        Origin = EffectOrigin.Caster,
                        Variants = BuildThornSpikes(),
                        RingCount = 4,
                        FirstRingRadius = 1.3f,
                        RingSpacing = 1.15f,
                        DensityPerMeter = 0.62f,
                        SpreadSpeed = 15f,
                        ScaleRange = new Vector2(0.75f, 1.15f),
                        OuterScale = 0.8f,
                        OutwardLean = 4f
                    },
                    FloorVfx("NovaGreen", EffectOrigin.Caster, 1f, 2f),
                    FloorVfx("LeafExplosion", EffectOrigin.Caster, 1.6f, 2f),
                    FloorVfx("HitDustExplosion", EffectOrigin.Caster, 1.4f, 2f),
                    new CameraShakeEffect { Strength = 0.25f },
                    Area(EffectOrigin.Caster, radius, Damage(60f, 1.2f), Knockback(3.5f))
                }
            });
        }

        #endregion

        #region --- THỔ ---

        private static AbilitySO BuildEarthSkill1()
        {
            return CreateAbility(new AbilitySpec
            {
                AssetName = "Earth_Skill1_StoneWall",
                DisplayName = "Tường Đá",
                Description = "Đập tay xuống đất, dựng bức tường đá phía trước chặn mọi đòn đánh và đạn của kẻ địch. "
                              + "Hết thời gian tường nứt rồi vỡ thành nhiều mảnh.",
                Element = GameElement.Earth,
                Cooldown = 10f,
                Range = 3f,
                CastDuration = 0.6f,
                Indicator = SkillIndicatorType.Directional,
                Effects = new List<IAbilityEffect>
                {
                    new SpawnStructureEffect { Prefab = BuildWallPrefab(), ForwardDistance = 3f, Lifetime = 6f },
                    FloorVfx("HitDustExplosion", EffectOrigin.Caster, 1.1f, 2f),
                    new CameraShakeEffect { Strength = 0.25f }
                }
            });
        }

        private static AbilitySO BuildEarthSkill2()
        {
            const float radius = 2.5f;

            return CreateAbility(new AbilitySpec
            {
                AssetName = "Earth_Skill2_RockPillar",
                DisplayName = "Địa Chấn Thạch Trụ",
                Description = "Dồn năng lượng Thổ xuống đất, cột đá trồi lên ngay dưới chân kẻ địch, gây sát thương, hất tung và hóa đá.",
                Element = GameElement.Earth,
                Cooldown = 9f,
                Range = 7f,
                Radius = radius,
                CastDuration = 0.6f,
                Trigger = SkillTrigger2,
                Effects = new List<IAbilityEffect>
                {
                    FloorVfx("DustDirtyPoof", EffectOrigin.Point, 1.6f, 1.5f),
                    FloorVfx("MagicCircleSimpleYellow", EffectOrigin.Point, 0.8f, 1f),
                    Delayed(0.4f,
                        new SoundCueEffect { SoundKey = "earth_pillar" },
                        new GroundEruptionEffect
                        {
                            Variants = BuildRockPillars(isSmall: false),
                            RingCount = 0,
                            TargetRadius = radius,
                            TargetScale = 1f
                        },
                        new GroundEruptionEffect
                        {
                            Variants = BuildRockPillars(isSmall: true),
                            RingCount = 2,
                            FirstRingRadius = 1.3f,
                            RingSpacing = 0.95f,
                            DensityPerMeter = 0.8f,
                            SpreadSpeed = 16f,
                            ScaleRange = new Vector2(0.7f, 1.3f),
                            OuterScale = 0.7f,
                            OutwardLean = 24f
                        },
                        FloorVfx("HitDustExplosion", EffectOrigin.Point, 1.8f, 2f),
                        FloorVfx("GibletExplodeStone", EffectOrigin.Point, 1.2f, 3f),
                        new CameraShakeEffect { Strength = 0.35f },
                        Area(EffectOrigin.Point, radius, Damage(90f, 1.5f), Knockup(2.5f), Status(LoadStatus("Status_Petrify"))))
                }
            });
        }

        #endregion

        #region --- KIM ---

        /// <summary>
        /// Bốn chiêu của Kim giữ nguyên cơ chế, số liệu và tên đang có trong asset: lúc nhỏ là điện giật nảy và sóng kiếm
        /// hình quạt, lúc lớn là khiên thép và nhảy dập. Ở đây chỉ dựng lại phần nhìn, chạy nhiều lần không cộng dồn.
        /// </summary>
        private static AbilitySO[] PolishMetalKit()
        {
            AbilitySO lightning = LoadAbility("Metal_Skill1_ChainLightning");
            PolishChainLightning(lightning);

            AbilitySO bladeWave = LoadAbility("Metal_Skill2_BladeWave");
            PolishBladeWave(bladeWave);

            PolishSteelAegis(LoadAbility("Titan_Skill1_SteelAegis"));
            PolishQuakeSlam(LoadAbility("Titan_Skill2_QuakeSlam"));

            return new[] { lightning, bladeWave, LoadAbility("Metal_Ultimate_TitanForm") };
        }

        /// <summary>Kiếm tích điện sáng lên trong lúc tụ, tia sét vàng dày hơn, mỗi kẻ bị giật có vòng điện dưới chân.</summary>
        private static void PolishChainLightning(AbilitySO ability)
        {
            ability.CastEffects = new List<IAbilityEffect>
            {
                new WeaponGlowEffect { GlowMaterial = SwordGlowMaterial(), Duration = ability.TotalCastDuration + 0.5f },
                new VfxCueEffect
                {
                    Prefab = LoadVfx("LightningOrbSharpYellow"),
                    AttachPoint = "Sword_low",
                    FollowAttachPoint = true,
                    LocalOffset = new Vector3(0f, 7f, 0f),
                    // Kiếm nằm trong xương có tỉ lệ rất nhỏ nên hệ số phải lớn để bù lại.
                    Scale = 9f,
                    Lifetime = ability.TotalCastDuration + 0.3f,
                    StopWhenInterrupted = true
                }
            };

            RemoveVisuals(ability.Effects);
            ability.Effects.Insert(0, FacingVfx("LightningMuzzleYellow", EffectOrigin.Caster, new Vector3(0f, 0.9f, 0.9f), 1.4f, 1f));
            ability.Effects.Add(new CameraShakeEffect { Strength = 0.14f });

            ChainEffect chain = ability.Effects.OfType<ChainEffect>().First();
            chain.ArcPrefab = BuildLightningArcPrefab();
            chain.ArcLifetime = 0.38f;
            chain.ImpactScale = 0.65f;
            RemoveVisuals(chain.HitEffects);
            chain.HitEffects.Add(FloorVfx("NovaLightningYellow", EffectOrigin.Point, 0.35f, 1.2f));
            EditorUtility.SetDirty(ability);
        }

        /// <summary>Ba lưỡi kiếm khí bằng mesh bay xòe theo hình quạt, thay cho vệt chém dạng hạt.</summary>
        private static void PolishBladeWave(AbilitySO ability)
        {
            ability.CastEffects = new List<IAbilityEffect>
            {
                new WeaponGlowEffect { GlowMaterial = SwordGlowMaterial(), Duration = ability.TotalCastDuration + 0.4f }
            };

            RemoveVisuals(ability.Effects);
            ConeWaveEffect wave = ability.Effects.OfType<ConeWaveEffect>().First();
            float flight = wave.Range / wave.Speed;
            wave.SlashPrefab = BuildSlash("GoldSlash", 0.07f, flight - 0.1f, 0.2f);
            wave.SlashScale = 1.5f;
            wave.FloorTrailScale = 1f;
            ability.Effects.Add(FacingVfx("SwordHitMagicYellow", EffectOrigin.Caster, new Vector3(0f, 0.9f, 1f), 0.9f, 1f));
            ability.Effects.Add(FloorVfx("HitDustExplosion", EffectOrigin.Caster, 0.9f, 1.5f));
            ability.Effects.Add(new CameraShakeEffect { Strength = 0.2f });
            EditorUtility.SetDirty(ability);
        }

        private static void PolishSteelAegis(AbilitySO ability)
        {
            RemoveVisuals(ability.Effects);
            ability.Effects.Add(FloorVfx("ExplosionNovaFire", EffectOrigin.Caster, 0.8f, 2f));
            ability.Effects.Add(FloorVfx("NovaLightningYellow", EffectOrigin.Caster, 0.7f, 1.5f));
            ability.Effects.Add(FacingVfx("StarlineExplosionOrange", EffectOrigin.Caster, new Vector3(0f, 1.2f, 0f), 1f, 2f));
            ability.Effects.Add(new CameraShakeEffect { Strength = 0.15f });
            EditorUtility.SetDirty(ability);

            // Viền cam quá đậm chồng lên viền vàng của dạng lớn làm cả thân cháy sáng, không còn thấy giáp.
            StatusDefinitionSO aegis = LoadStatus("Status_TitanAegis");
            aegis.RimColor = new Color(1f, 0.45f, 0.08f, 0.5f);
            EditorUtility.SetDirty(aegis);
        }

        /// <summary>Cú dập làm mặt đất vỡ: đá nhọn trồi quanh điểm đáp, mảnh đá văng và sóng điện.</summary>
        private static void PolishQuakeSlam(AbilitySO ability)
        {
            LeapSlamEffect slam = ability.Effects.OfType<LeapSlamEffect>().First();

            RemoveVisuals(slam.TakeoffEffects);
            slam.TakeoffEffects.Add(FloorVfx("DustDirtyPoof", EffectOrigin.Caster, 1.5f, 2f));

            RemoveVisuals(slam.LandingEffects);
            slam.LandingEffects.AddRange(new IAbilityEffect[]
            {
                new GroundEruptionEffect
                {
                    Variants = BuildRockPillars(isSmall: true),
                    RingCount = 2,
                    FirstRingRadius = 1.9f,
                    RingSpacing = 1.2f,
                    DensityPerMeter = 0.7f,
                    SpreadSpeed = 18f,
                    ScaleRange = new Vector2(0.7f, 1.15f),
                    OuterScale = 0.65f,
                    OutwardLean = 26f
                },
                FloorVfx(BuildRockDebris(), EffectOrigin.Point, 1f, 2.5f),
                FloorVfx("NovaLightningYellow", EffectOrigin.Point, 1f, 1.5f),
                FloorVfx("ExplosionNovaFire", EffectOrigin.Point, 1.1f, 2f),
                FloorVfx("HitDustExplosion", EffectOrigin.Point, 2f, 2.5f),
                FloorVfx("ExplosionDecalFire", EffectOrigin.Point, 1.4f, 4f)
            });
            EditorUtility.SetDirty(ability);
        }

        /// <summary>Bỏ các effect chỉ để nhìn, giữ sát thương, trạng thái, khiên và di chuyển.</summary>
        private static void RemoveVisuals(List<IAbilityEffect> effects)
        {
            effects.RemoveAll(effect => effect is VfxCueEffect || effect is CameraShakeEffect || effect is GroundEruptionEffect);
        }

        #endregion

        #region --- THỦY ---

        private static AbilitySO BuildWaterSkill1()
        {
            return CreateAbility(new AbilitySpec
            {
                AssetName = "Water_Skill1_AquaShield",
                DisplayName = "Thủy Hộ Thuẫn",
                Description = "Gọi dòng nước xoáy quanh bản thân và đồng minh gần đó, tạo lớp khiên hấp thụ sát thương. "
                              + "Khiên vỡ hoặc hết thời gian thì lớp nước tan ra.",
                Element = GameElement.Water,
                Cooldown = 10f,
                CastDuration = 0.6f,
                Indicator = SkillIndicatorType.None,
                CastVfx = "MagicChargeBlue",
                CastVfxScale = 0.8f,
                Effects = new List<IAbilityEffect>
                {
                    FloorVfx("MagicCircleBlue", EffectOrigin.Caster, 0.8f, 1.6f),
                    FloorVfx("NovaBlue", EffectOrigin.Caster, 0.6f, 1.6f),
                    FloorVfx("WaterExplosionRound", EffectOrigin.Caster, 1.2f, 1.5f),
                    AllyArea(8f, new ShieldEffect
                    {
                        ShieldAmount = 150f,
                        Duration = 6f,
                        BodyVfxPrefab = BuildWaterShield(),
                        BodyVfxOffset = Vector3.up * 1f
                    })
                }
            });
        }

        private static AbilitySO BuildWaterSkill2()
        {
            const float radius = 4f;
            const float duration = 5f;
            const float rainDelay = 0.7f;
            const float fadeOut = 0.9f;

            return CreateAbility(new AbilitySpec
            {
                AssetName = "Water_Skill2_Rain",
                DisplayName = "Mưa Thủy Nguyên",
                Description = "Gọi mây nước phía trên khu vực chỉ định. Sau giây lát mưa đổ xuống, gây sát thương theo từng đợt, làm ướt và làm chậm kẻ địch.",
                Element = GameElement.Water,
                Cooldown = 10f,
                Range = 9f,
                Radius = radius,
                CastDuration = 0.6f,
                Trigger = SkillTrigger2,
                CastVfx = "MagicChargeBlue",
                CastVfxScale = 0.8f,
                Effects = new List<IAbilityEffect>
                {
                    new VfxCueEffect
                    {
                        Prefab = BuildRainfall(radius, rainDelay),
                        Origin = EffectOrigin.Point,
                        SnapToGround = true,
                        Lifetime = rainDelay + duration + fadeOut,
                        FadeOut = fadeOut
                    },
                    Delayed(rainDelay,
                        new ZoneDamageEffect
                        {
                            Radius = radius,
                            Duration = duration,
                            TickInterval = 1f,
                            DamagePerTickMultiplier = 0.25f,
                            ZoneVFXPrefab = LoadZonePrefab(),
                            AppliedStatus = LoadStatus("Status_Wet")
                        },
                        new SoundCueEffect { SoundKey = "water_rain_loop", LoopDuration = duration })
                }
            });
        }

        #endregion

        #region --- VFX ---

        /// <summary>VFX nằm trên mặt đất, giữ góc xoay gốc của prefab và tắt tiếng có sẵn.</summary>
        private static VfxCueEffect FloorVfx(string prefabName, EffectOrigin origin, float scale, float lifetime) =>
            FloorVfx(LoadVfx(prefabName), origin, scale, lifetime);

        private static VfxCueEffect FloorVfx(GameObject prefab, EffectOrigin origin, float scale, float lifetime)
        {
            return new VfxCueEffect
            {
                Prefab = prefab,
                Origin = origin,
                Scale = scale,
                Lifetime = lifetime,
                SnapToGround = true,
                KeepPrefabRotation = true,
                MuteBuiltInAudio = true,
                Offset = Vector3.up * 0.06f
            };
        }

        private static VfxCueEffect LingeringFloorVfx(string prefabName, EffectOrigin origin, float scale, float lifetime, float fadeOut)
        {
            VfxCueEffect cue = FloorVfx(prefabName, origin, scale, lifetime);
            cue.FadeOut = fadeOut;
            return cue;
        }

        /// <summary>VFX đặt theo hướng ra đòn: x sang phải, y lên, z ra trước.</summary>
        private static VfxCueEffect FacingVfx(string prefabName, EffectOrigin origin, Vector3 localOffset, float scale, float lifetime)
        {
            return new VfxCueEffect
            {
                Prefab = LoadVfx(prefabName),
                Origin = origin,
                LocalOffset = localOffset,
                Scale = scale,
                Lifetime = lifetime,
                KeepPrefabRotation = true
            };
        }

        #endregion
    }
}
