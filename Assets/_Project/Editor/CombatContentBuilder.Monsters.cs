using System.Collections.Generic;
using System.Linq;
using Game.Animation.Hero;
using Game.Combat;
using Game.Combat.Abilities;
using Game.Combat.Abilities.BasicAttack;
using Game.Combat.Abilities.Effects;
using Game.Combat.Feedback;
using Game.Data.Hero;
using Game.Gameplay.AI.Controllers;
using Game.Gameplay.AI.GOAP.Actions;
using Game.Gameplay.Entities;
using Game.Monster;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Editor.Combat
{
    /// <summary>
    /// Skill, VFX, animator và prefab của 4 quái trong tài liệu DATN: tinh anh ải 1 (Goblin), tinh anh ải 2 (Boss_Fire),
    /// boss ải 1 (song kiếm), boss ải 2 (nhảy đấm đất). Mỗi con một đòn thường và một skill.
    /// Chạy lại được nhiều lần: asset có sẵn được ghi đè thông số, prefab goblin chỉ tạo khi chưa có.
    /// Menu: Tools > Combat > Build Monster Kits
    /// </summary>
    public static partial class CombatContentBuilder
    {
        private const string MonsterKitFolder = AbilityFolder + "/Monsters";
        private const string MonsterPrefabFolder = "Assets/_Project/02_Prefabs/Monster";
        private const string MonsterVfxFolder = CombatPrefabFolder + "/Monsters";
        private const string MonsterAnimationFolder = "Assets/_Project/Game/Features/Monster/Animation";
        private const string AiActionFolder = "Assets/_Project/Game/Features/AI/_Actions";
        private const string BossArtFolder = "Assets/_Project/02_Art/3D/Monsters/Boss";

        private const string GoblinModelPath = BossArtFolder + "/S1_Elite/Elite_S1.fbx";
        private const string GoblinMaterialPath = BossArtFolder + "/S1_Elite/M_Elite_S1.mat";
        private const string GoblinPrefabName = "Elite_Stage1";

        private const float ClipFps = 30f;

        [MenuItem("Tools/Combat/Build Monster Kits")]
        public static void BuildMonsterKitsMenu()
        {
            EnsureFolder(MonsterVfxFolder);
            EnsureFolder(MonsterKitFolder);

            BuildGoblinKit();
            BuildFireEliteKit();
            BuildStage1BossKit();
            BuildStage2BossKit();

            AssetDatabase.SaveAssets();
            Debug.Log("[Content] Đã dựng skill và setup 4 quái theo tài liệu.");
        }

        // ---------------- Tinh anh ải 1: Goblin ----------------

        /// <summary>Đâm Chùy Mạnh: kéo chùy ra sau tụ lực rồi đâm thẳng về phía trước.</summary>
        private static void BuildGoblinKit()
        {
            const float length = 5.2f;
            const float width = 2f;
            // CHR_OrcElite_Skill1: giữ thế tụ lực tới frame 27, tay đâm hết tầm ở frame 33.
            const float release = 33f / ClipFps;
            const string mace = "cc_weapon.r";
            var maceHead = new Vector3(0f, 0.65f, 0f);

            ConfigureGoblinModel();

            AbilitySO skill = CreateAbility(new AbilitySpec
            {
                Folder = MonsterKitFolder,
                AssetName = "EliteS1_PowerThrust",
                DisplayName = "Đâm Chùy Mạnh",
                Description = "Kéo tay cầm chùy ra sau, hạ thấp trọng tâm tụ lực rồi đâm mạnh chùy về phía trước theo đường thẳng, gây sát thương lớn.",
                Element = GameElement.Wood,
                Cooldown = 7f,
                Range = length,
                Radius = 0f,
                CastDuration = release,
                Indicator = SkillIndicatorType.Directional,
                Effects = new List<IAbilityEffect>
                {
                    new LineStrikeEffect { Length = length, Width = width, HitEffects = new List<IAbilityEffect> { Damage(0f, 2f) } },
                    BoneVfx(Trail("Trail_Wood", GameElement.Wood, 0.55f), mace, maceHead, 1f, 0.6f),
                    // Quạt rất hẹp chạy dọc dải đâm cho thấy lực đi thẳng.
                    Shockwave("Shockwave_Wood", GameElement.Wood, length, 22f, 26f),
                    FrontVfx("EnergyNovaMuzzleGreen", new Vector3(0f, 1.1f, 2.4f), 2.2f, 1.5f),
                    FrontVfx("SwordHitGreenCritical", new Vector3(0f, 1.1f, 2.6f), 2f, 1.5f),
                    FlatVfx("HitDustExplosion", new Vector3(0f, 0f, 2.6f), 1.4f, 2f),
                    FlatVfx("GibletExplodeGrass", new Vector3(0f, 0f, 3.8f), 1.3f, 2f),
                    new CameraShakeEffect { Strength = 0.18f, Radius = 12f }
                }
            });
            skill.RecoveryDuration = 0.85f;
            skill.Telegraph = new AbilityTelegraph { Shape = TelegraphShape.Line, Length = length, Width = width };
            skill.CastEffects = new List<IAbilityEffect> { ChargeVfx("MagicChargeGreen", mace, maceHead, 0.3f, release) };
            skill.CastSoundKey = "titan_cast";
            skill.ExecuteSoundKey = "swing_finisher";
            EditorUtility.SetDirty(skill);

            var basic = GetOrCreate<BasicAttackSO>(MonsterKitFolder + "/EliteS1_Basic.asset");
            ConfigureMelee(basic, GameElement.Wood, cooldown: 2.3f, moveLock: 1.5f, hits: 1,
                new ComboStep { DamageMultiplier = 1.1f, Range = 3.6f, ArcAngle = 120f, LungeDistance = 0.4f, SlashRoll = 55f });

            HeroAnimationConfig config = BuildGoblinAnimation(out AnimatorController animator);
            CreateGoblinPrefab(config, animator, basic);
            AssignMonsterSkill(GoblinPrefabName, skill, SkillAction("Action_Skill_PowerThrust", 0f, 4.2f));
        }

        /// <summary>Clip của Elite_S1 import mặc định nên chưa lặp và chưa có event trúng đòn.</summary>
        private static void ConfigureGoblinModel()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(GoblinModelPath);
            // Mặc định FBX này không tạo avatar nên model không có Animator.
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

            // CHR_OrcElite_Attack: chùy quét ngang trước mặt ở frame 25.
            const float attackHitFrame = 25f;

            ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.loopTime = clip.name.EndsWith("_Idle") || clip.name.EndsWith("_Run");
                if (!clip.name.EndsWith("_Attack")) continue;

                clip.events = new[]
                {
                    new AnimationEvent
                    {
                        functionName = nameof(HeroAnimatorController.OnAnimationTransitionEvent),
                        time = attackHitFrame / (clip.lastFrame - clip.firstFrame)
                    }
                };
            }
            importer.clipAnimations = clips;

            // Tách material ra file riêng như các boss khác để chỉnh được trong Editor.
            var material = AssetDatabase.LoadAssetAtPath<Material>(GoblinMaterialPath);
            Material embedded = AssetDatabase.LoadAllAssetsAtPath(GoblinModelPath).OfType<Material>().FirstOrDefault();
            if (material == null && embedded != null)
            {
                material = new Material(embedded);
                AssetDatabase.CreateAsset(material, GoblinMaterialPath);
            }
            if (material != null && embedded != null)
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), material);
            }
            importer.SaveAndReimport();
        }

        private static HeroAnimationConfig BuildGoblinAnimation(out AnimatorController controller)
        {
            string path = MonsterAnimationFolder + "/EliteStage1_Animator.controller";
            controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
                controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
                controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
                controller.AddParameter("IsFalling", AnimatorControllerParameterType.Bool);
                controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
                controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

                AnimatorStateMachine machine = controller.layers[0].stateMachine;
                AnimatorState idle = AddState(machine, "Idle", LoadClip(GoblinModelPath, "CHR_OrcElite_Idle"), new Vector3(300f, 0f));
                AnimatorState run = AddState(machine, "Run", LoadClip(GoblinModelPath, "CHR_OrcElite_Run"), new Vector3(300f, 120f));
                AnimatorState attack = AddState(machine, "Attack", LoadClip(GoblinModelPath, "CHR_OrcElite_Attack"), new Vector3(600f, 0f));
                AnimatorState death = AddState(machine, "Death", LoadClip(GoblinModelPath, "CHR_OrcElite_Die"), new Vector3(600f, 200f));
                machine.defaultState = idle;
                attack.speed = 1.3f;

                AddTransition(idle, run, 0.15f).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
                AddTransition(run, idle, 0.15f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
                AddExitTransition(attack, idle);
                AddAnyStateTrigger(machine, attack, "Attack", 0.08f);
                AddAnyStateTrigger(machine, death, "Death", 0.05f);
            }

            AddSkillState(controller, LoadClip(GoblinModelPath, "CHR_OrcElite_Skill1"));
            return ConfigureSkillAnimation("EliteStage1_AnimConfig");
        }

        /// <summary>
        /// Dựng prefab goblin từ khung của Boss_Stage1 (CharacterController, chỉ số, thanh máu, vòng chọn),
        /// thay model và dùng EnemyBotController vì tinh anh không có pha 2.
        /// </summary>
        private static void CreateGoblinPrefab(HeroAnimationConfig config, AnimatorController animator, BasicAttackSO basic)
        {
            const float modelScale = 1.9f;
            string path = $"{MonsterPrefabFolder}/{GoblinPrefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

            GameObject root = PrefabUtility.LoadPrefabContents($"{MonsterPrefabFolder}/Boss_Stage1.prefab");
            try
            {
                root.name = GoblinPrefabName;
                Transform visual = root.transform.Find("Visual");
                foreach (Transform child in visual.Cast<Transform>().ToList()) Object.DestroyImmediate(child.gameObject);

                var body = root.GetComponent<CharacterController>();
                body.height = 2.8f;
                body.radius = 0.75f;
                body.center = new Vector3(0f, 1.42f, 0f);

                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(GoblinModelPath), visual);
                model.name = "Model";
                model.transform.localScale = Vector3.one * modelScale;
                var modelAnimator = model.GetComponent<Animator>();
                modelAnimator.runtimeAnimatorController = animator;
                modelAnimator.applyRootMotion = false;

                var bridge = new SerializedObject(model.AddComponent<HeroAnimatorController>());
                bridge.FindProperty("config").objectReferenceValue = config;
                bridge.FindProperty("animator").objectReferenceValue = modelAnimator;
                bridge.FindProperty("characterController").objectReferenceValue = body;
                bridge.ApplyModifiedPropertiesWithoutUndo();

                Object.DestroyImmediate(root.GetComponent<BossBotController>());
                var bot = new SerializedObject(root.AddComponent<EnemyBotController>());
                AssignList(bot.FindProperty("goapGoals"), LoadAll("Assets/_Project/Game/Features/AI/_GOAPGoals", "GOAPGoal_KillHero", "GOAPGoal_ReturnToSpawn"));
                AssignList(bot.FindProperty("availableActions"), LoadAll(AiActionFolder, "Action_MoveToTarget_Boss", "Action_MeleeAttack", "Action_ReturnToSpawn"));
                bot.FindProperty("detectionRadius").floatValue = 14f;
                bot.FindProperty("spellRange").floatValue = 6f;
                bot.FindProperty("meleeRange").floatValue = 3f;
                bot.FindProperty("maxDistanceFromSpawn").floatValue = 24f;
                bot.FindProperty("targetLayerMask").intValue = LayerMask.GetMask("Hero");
                bot.ApplyModifiedPropertiesWithoutUndo();

                var actor = new SerializedObject(root.GetComponent<HeroInstance>());
                actor.FindProperty("_moveSpeed").floatValue = 3.8f;
                actor.FindProperty("_rotationSpeed").floatValue = 9f;
                actor.FindProperty("element").intValue = (int)GameElement.Wood;
                actor.FindProperty("basicAttackConfig").objectReferenceValue = basic;
                actor.FindProperty("animatorController").objectReferenceValue = model.GetComponent<HeroAnimatorController>();
                actor.ApplyModifiedPropertiesWithoutUndo();

                var stats = new SerializedObject(root.GetComponent<MonsterInstance>());
                stats.FindProperty("displayName").stringValue = "Chiến Binh Goblin";
                stats.FindProperty("maxHp").floatValue = 6000f;
                stats.FindProperty("attack").floatValue = 115f;
                stats.FindProperty("defense").floatValue = 45f;
                stats.FindProperty("deathClipDuration").floatValue = LoadClip(GoblinModelPath, "CHR_OrcElite_Die").length;
                stats.FindProperty("sinkDepth").floatValue = 2.4f;
                stats.FindProperty("respawnDelay").floatValue = 30f;
                stats.ApplyModifiedPropertiesWithoutUndo();

                Transform healthBar = root.transform.Find("ActorHealthBar");
                healthBar.localPosition = new Vector3(0f, 3.5f, 0f);
                healthBar.localScale = new Vector3(2.1f, 0.2f, 1f);
                root.transform.Find("TargetIndicator").localScale = Vector3.one * 2.1f;

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------------- Tinh anh ải 2: Boss_Fire ----------------

        /// <summary>Song Quyền: đứng yên kéo hai tay ra sau tụ lực rồi đấm cả hai nắm đấm về phía trước.</summary>
        private static void BuildFireEliteKit()
        {
            const float reach = 5.5f;
            const float arc = 110f;
            // CHR_BossFire_Skill1: tụ lực tới frame 47, hai nắm đấm vươn hết ở frame 51-54.
            const float release = 51f / ClipFps;
            var fist = new Vector3(0f, 0.3f, 0f);

            AbilitySO skill = CreateAbility(new AbilitySpec
            {
                Folder = MonsterKitFolder,
                AssetName = "EliteS2_DoubleFistSmash",
                DisplayName = "Song Quyền",
                Description = "Đứng yên, kéo hai tay ra sau tụ lực rồi vung đồng thời hai nắm đấm về phía trước, gây sát thương lớn ở phía trước.",
                Element = GameElement.Fire,
                Cooldown = 9f,
                Range = reach,
                Radius = 0f,
                CastDuration = release,
                Indicator = SkillIndicatorType.Directional,
                Effects = new List<IAbilityEffect>
                {
                    Area(EffectOrigin.Caster, reach, arc, Damage(0f, 2.1f)),
                    Shockwave("Shockwave_Fire", GameElement.Fire, reach, arc, 22f),
                    FrontVfx("NukeVerticalExplosionFire", new Vector3(0f, 0.1f, 3f), 0.8f, 3f),
                    FrontVfx("EnergyNovaMuzzleFire", new Vector3(0f, 1.9f, 2.6f), 3f, 1.5f),
                    FrontVfx("ExplosionFireballSharpFire", new Vector3(0f, 1.7f, 3f), 2f, 2f),
                    FlatVfx("ExplosionDecalFire", new Vector3(0f, 0.05f, 3f), 2.2f, 4f),
                    new CameraShakeEffect { Strength = 0.3f, Radius = 15f }
                }
            });
            skill.RecoveryDuration = 0.95f;
            skill.Telegraph = new AbilityTelegraph { Shape = TelegraphShape.Cone, Length = reach, Angle = arc };
            skill.CastEffects = new List<IAbilityEffect>
            {
                ChargeVfx("MagicChargeYellow", "hand.l", fist, 0.3f, release),
                ChargeVfx("MagicChargeYellow", "hand.r", fist, 0.3f, release),
                BoneVfx(LoadVfx("ToonFireTrail"), "hand.l", fist, 1.4f, release + 0.8f, interruptible: true),
                BoneVfx(LoadVfx("ToonFireTrail"), "hand.r", fist, 1.4f, release + 0.8f, interruptible: true)
            };
            skill.CastSoundKey = "titan_cast";
            skill.ExecuteSoundKey = "titan_apply";
            EditorUtility.SetDirty(skill);

            // Nhịp 1 là tay phải, nhịp 2 là tay trái (theo event của clip Attack).
            SetSwingVfx("BossFire_Basic", "EnergyNovaMuzzleFire", 1.8f, 0.6f);
            AddSkillState("BossFire", BossArtFolder + "/S2_Elite/2012_Boss_Fire.fbx", "CHR_BossFire_Skill1");
            AssignMonsterSkill("Boss_Fire", skill, SkillAction("Action_Skill_DoubleFistSmash", 0f, 5.2f));
        }

        // ---------------- Boss ải 1: song kiếm ----------------

        /// <summary>Song Kiếm Trảm: nhảy cao, giơ hai kiếm rồi lao xuống chém ở điểm đáp.</summary>
        private static void BuildStage1BossKit()
        {
            const float radius = 4.2f;
            // CHR_BossStone_Skill1: rời đất ở frame 8, kiếm chạm đất ở frame 27. Pha nhún chạy nửa tốc độ cho kịp né.
            const float windupSpeed = 0.5f;
            const float takeoff = 8f / ClipFps / windupSpeed;
            const float flight = 19f / ClipFps;
            var blade = new Vector3(0f, 0.55f, 0f);
            GameObject trail = Trail("Trail_Earth", GameElement.Earth, 0.9f);

            AbilitySO skill = CreateLeapSkill(new AbilitySpec
            {
                AssetName = "BossS1_DualSwordSlam",
                DisplayName = "Song Kiếm Trảm",
                Description = "Nhún người bật nhảy lên cao, giơ hai kiếm qua đầu rồi lao xuống chém đồng thời hai kiếm, gây sát thương trong vùng tại điểm đáp.",
                Element = GameElement.Earth,
                Cooldown = 8f,
                Radius = radius,
                CastDuration = takeoff
            }, new LeapSlamEffect
            {
                MaxDistance = 7f,
                LeapDuration = flight,
                LeapHeight = 1.4f,
                RecoveryLock = 0.75f,
                TakeoffEffects = new List<IAbilityEffect>
                {
                    FlatVfx("HitDustExplosion", Vector3.zero, 1.5f, 2f),
                    BoneVfx(trail, "cc_sword.l", blade, 1f, flight + 0.35f),
                    BoneVfx(trail, "cc_sword.r", blade, 1f, flight + 0.35f)
                },
                LandingEffects = new List<IAbilityEffect>
                {
                    Area(EffectOrigin.Point, radius, Damage(0f, 2.2f)),
                    Shockwave("Shockwave_Earth", GameElement.Earth, radius, 360f, 16f),
                    FlatVfx("GibletExplodeStone", new Vector3(0f, 0.2f, 1f), 1.8f, 2.5f),
                    FlatVfx("SwordHitYellowCritical", new Vector3(0.8f, 0.3f, 0.6f), 2.2f, 1.5f),
                    FlatVfx("SwordHitYellowCritical", new Vector3(-0.8f, 0.3f, 0.6f), 2.2f, 1.5f),
                    FlatVfx("HitDustExplosion", new Vector3(0f, 0f, 0.6f), 2.4f, 2f),
                    new CameraShakeEffect { Strength = 0.35f, Radius = 16f }
                }
            }, windupSpeed);

            // Hai kiếm chém luân phiên: một lượt ngang, một lượt chéo.
            var basic = AssetDatabase.LoadAssetAtPath<BasicAttackSO>(MonsterKitFolder + "/BossStage1_Basic.asset");
            ComboStep slash = basic.GetComboStep(0);
            ComboStep horizontal = slash;
            horizontal.SlashRoll = 0f;
            ComboStep diagonal = slash;
            diagonal.SlashRoll = 40f;
            basic.Combo = new List<ComboStep> { horizontal, diagonal };
            basic.ComboResetTime = 6f;
            EditorUtility.SetDirty(basic);

            AddSkillState("BossStage1", BossArtFolder + "/Boss_Stage_1/2012_CHR_BossStone.fbx", "CHR_BossStone_Skill1");
            AssignMonsterSkill("Boss_Stage1", skill, SkillAction("Action_Skill_DualSwordSlam", 0f, 8.5f));
        }

        // ---------------- Boss ải 2: nhảy đấm đất ----------------

        /// <summary>Nhảy Đấm Đất: hạ trọng tâm, bật lên cao rồi đấm xuống, sóng xung kích lan quanh chỗ đáp.</summary>
        private static void BuildStage2BossKit()
        {
            const float radius = 5.2f;
            // CHR_BossS2_Skill1: rời đất ở frame 14, nắm đấm chạm đất ở frame 36.
            const float windupSpeed = 0.7f;
            const float takeoff = 14f / ClipFps / windupSpeed;
            const float flight = 22f / ClipFps;
            // Clip đập xuống bằng tay phải của model.
            const string slamHand = "hand.r";

            AbilitySO skill = CreateLeapSkill(new AbilitySpec
            {
                AssetName = "BossS2_JumpSlam",
                DisplayName = "Nhảy Đấm Đất",
                Description = "Hạ thấp trọng tâm, bật nhảy lên cao rồi đấm mạnh xuống đất, tạo sóng xung kích gây sát thương quanh vị trí đáp.",
                Element = GameElement.Fire,
                Cooldown = 10f,
                Radius = radius,
                CastDuration = takeoff
            }, new LeapSlamEffect
            {
                MaxDistance = 7f,
                LeapDuration = flight,
                LeapHeight = 0.8f,
                RecoveryLock = 1.1f,
                TakeoffEffects = new List<IAbilityEffect>
                {
                    FlatVfx("HitDustExplosion", Vector3.zero, 2.2f, 2f),
                    BoneVfx(Trail("Trail_Fire", GameElement.Fire, 1f), slamHand, Vector3.zero, 1f, flight + 0.35f),
                    BoneVfx(LoadVfx("ToonFireTrail"), slamHand, Vector3.zero, 1.6f, flight + 0.35f)
                },
                LandingEffects = new List<IAbilityEffect>
                {
                    Area(EffectOrigin.Point, radius, Damage(0f, 2.4f)),
                    Shockwave("Shockwave_Fire", GameElement.Fire, radius, 360f, 16f),
                    FrontVfx("NukeVerticalExplosionFire", new Vector3(0f, 0.1f, 1.2f), 1.2f, 3f),
                    FlatVfx("GibletExplodeStone", new Vector3(0f, 0.2f, 1.6f), 2.4f, 2.5f),
                    FlatVfx("ExplosionDecalFire", new Vector3(0f, 0.05f, 1.6f), 2.6f, 5f),
                    FlatVfx("HitDustExplosion", new Vector3(0f, 0f, 1.6f), 3f, 2f),
                    new CameraShakeEffect { Strength = 0.5f, Radius = 20f }
                }
            }, windupSpeed);

            SetSwingVfx("BossStage2_Basic", "EnergyNovaMuzzleFire", 2f, 0.5f);
            AddSkillState("BossStage2", BossArtFolder + "/S2_Boss/2012_Boss_S2.fbx", "CHR_BossS2_Skill1");
            AssignMonsterSkill("Boss_Stage2", skill, SkillAction("Action_Skill_JumpSlam", 0f, 9f));
        }

        // ---------------- Skill ----------------

        /// <summary>Skill nhảy đập: điểm đáp chốt lúc bắt đầu cast, vòng cảnh báo nằm đúng chỗ đáp và đầy đúng lúc chạm đất.</summary>
        private static AbilitySO CreateLeapSkill(AbilitySpec spec, LeapSlamEffect leap, float windupSpeed)
        {
            leap.LockLandingAtCast = true;
            leap.StopShortOfTarget = 1.5f;
            leap.LandingShake = 0f;
            leap.LandingSoundKey = "land";

            spec.Folder = MonsterKitFolder;
            spec.Range = leap.MaxDistance;
            spec.Indicator = SkillIndicatorType.AreaTarget;
            spec.Effects = new List<IAbilityEffect> { leap };

            AbilitySO skill = CreateAbility(spec);
            skill.AnimationSpeed = windupSpeed;
            skill.Telegraph = new AbilityTelegraph { ImpactDelay = leap.LeapDuration };
            skill.CastSoundKey = "titan_cast";
            skill.ExecuteSoundKey = "swing_finisher";
            EditorUtility.SetDirty(skill);
            return skill;
        }

        private static CastBossSkillAction SkillAction(string assetName, float minRange, float maxRange)
        {
            var action = GetOrCreate<CastBossSkillAction>($"{AiActionFolder}/{assetName}.asset");
            var serialized = new SerializedObject(action);
            serialized.FindProperty("actionName").stringValue = assetName.Replace("Action_", "").Replace('_', ' ');
            // Rẻ hơn đánh thường (cost 1) nên hễ skill hồi xong và đúng tầm thì được chọn trước.
            serialized.FindProperty("cost").floatValue = 0.5f;
            serialized.FindProperty("skillIndex").intValue = AbilitySlot.Skill1;
            serialized.FindProperty("minRange").floatValue = minRange;
            serialized.FindProperty("maxRange").floatValue = maxRange;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return action;
        }

        private static void AssignMonsterSkill(string prefabName, AbilitySO skill, CastBossSkillAction action)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope($"{MonsterPrefabFolder}/{prefabName}.prefab"))
            {
                var actor = new SerializedObject(scope.prefabContentsRoot.GetComponent<HeroInstance>());
                AssignList(actor.FindProperty("abilities"), new[] { skill });
                actor.ApplyModifiedPropertiesWithoutUndo();

                var bot = new SerializedObject(scope.prefabContentsRoot.GetComponent<EnemyBotController>());
                AddIfMissing(bot.FindProperty("availableActions"), action);
                // Pha 2 của boss dùng danh sách riêng, thiếu ở đây thì dưới 50% máu boss mất skill.
                SerializedProperty phase2 = bot.FindProperty("phase2AvailableActions");
                if (phase2 != null) AddIfMissing(phase2, action);
                bot.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void AddIfMissing(SerializedProperty list, Object item)
        {
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) return;
            }
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
        }

        private static Object[] LoadAll(string folder, params string[] assetNames)
        {
            return assetNames.Select(assetName => AssetDatabase.LoadAssetAtPath<Object>($"{folder}/{assetName}.asset")).ToArray();
        }

        // ---------------- Đòn thường ----------------

        private static void ConfigureMelee(BasicAttackSO attack, GameElement element, float cooldown, float moveLock, int hits, params ComboStep[] combo)
        {
            attack.Element = element;
            attack.IsMelee = true;
            attack.AttackCooldown = cooldown;
            attack.MoveLockDuration = moveLock;
            attack.HitsPerAttack = hits;
            attack.EnergyPerHit = 0f;
            attack.ShootShake = 0f;
            attack.Combo = new List<ComboStep>(combo);
            attack.ComboResetTime = 0f;
            EditorUtility.SetDirty(attack);
        }

        /// <summary>Đòn đấm: VFX nổ tại nắm đấm, tay phải trước tay trái sau, thay cho vệt chém.</summary>
        private static void SetSwingVfx(string attackName, string vfxName, float scale, float forwardOffset)
        {
            var attack = AssetDatabase.LoadAssetAtPath<BasicAttackSO>($"{MonsterKitFolder}/{attackName}.asset");
            GameObject prefab = LoadVfx(vfxName);
            attack.SwingVfx = new[] { "hand.r", "hand.l" }
                .Select(hand => new SwingVfx { Prefab = prefab, AttachPoint = hand, Scale = scale, ForwardOffset = forwardOffset })
                .ToList();
            EditorUtility.SetDirty(attack);
        }

        // ---------------- VFX ----------------

        /// <summary>VFX trước mặt người thi triển, hướng theo hướng ra đòn.</summary>
        private static IAbilityEffect FrontVfx(string prefabName, Vector3 localOffset, float scale, float lifetime)
        {
            return new VfxCueEffect
            {
                Prefab = LoadVfx(prefabName), Origin = EffectOrigin.Caster, LocalOffset = localOffset, Scale = scale, Lifetime = lifetime
            };
        }

        /// <summary>VFX nằm trên mặt đất: giữ góc xoay của prefab và hạ xuống đất tại chỗ.</summary>
        private static IAbilityEffect FlatVfx(string prefabName, Vector3 localOffset, float scale, float lifetime)
        {
            return new VfxCueEffect
            {
                Prefab = LoadVfx(prefabName),
                Origin = EffectOrigin.Caster,
                LocalOffset = new Vector3(localOffset.x, 0f, localOffset.z),
                Offset = Vector3.up * Mathf.Max(0.05f, localOffset.y),
                Scale = scale,
                Lifetime = lifetime,
                SnapToGround = true,
                KeepPrefabRotation = true
            };
        }

        /// <summary>VFX bám theo xương. offset tính theo trục của xương, vũ khí và cẳng tay đều dài theo trục Y.</summary>
        private static IAbilityEffect BoneVfx(GameObject prefab, string bone, Vector3 offset, float scale, float lifetime, bool interruptible = false)
        {
            return new VfxCueEffect
            {
                Prefab = prefab, AttachPoint = bone, FollowAttachPoint = true, LocalOffset = offset,
                Scale = scale, Lifetime = lifetime, StopWhenInterrupted = interruptible
            };
        }

        private static IAbilityEffect ChargeVfx(string prefabName, string bone, Vector3 offset, float scale, float lifetime)
        {
            return BoneVfx(LoadVfx(prefabName), bone, offset, scale, lifetime, interruptible: true);
        }

        private static IAbilityEffect Shockwave(string prefabName, GameElement element, float range, float arc, float speed)
        {
            return new ShockwaveVisualEffect { VisualPrefab = ShockwavePrefab(prefabName, element), Range = range, ArcAngle = arc, Speed = speed };
        }

        /// <summary>Bản màu theo hệ của ConeWave, chia cung mịn hơn để vòng tròn 360 độ không bị gãy góc.</summary>
        private static ConeWaveVisual ShockwavePrefab(string prefabName, GameElement element)
        {
            string path = $"{MonsterVfxFolder}/{prefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) AssetDatabase.CopyAsset(ConeWavePrefabPath, path);

            Color color = MonsterVfxColor(element);
            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                var visual = new SerializedObject(scope.prefabContentsRoot.GetComponent<ConeWaveVisual>());
                visual.FindProperty("arcSegments").intValue = 64;
                visual.FindProperty("edgeWidth").floatValue = 0.55f;
                visual.FindProperty("trailLength").floatValue = 2.6f;
                visual.FindProperty("edgeColor").colorValue = Color.Lerp(color, Color.white, 0.55f);
                visual.FindProperty("bodyColor").colorValue = new Color(color.r, color.g, color.b, 0.6f);
                visual.FindProperty("tailColor").colorValue = new Color(color.r, color.g, color.b, 0f);
                visual.ApplyModifiedPropertiesWithoutUndo();
            }
            return AssetDatabase.LoadAssetAtPath<ConeWaveVisual>(path);
        }

        /// <summary>Vệt sáng gắn vào vũ khí hoặc nắm đấm. Vũ khí của quái là SkinnedMesh nên WeaponTrail không dùng được.</summary>
        private static GameObject Trail(string prefabName, GameElement element, float width)
        {
            string path = $"{MonsterVfxFolder}/{prefabName}.prefab";
            var feedback = Resources.Load<CombatFeedbackSO>(CombatFeedbackSO.ResourcePath);
            Color color = MonsterVfxColor(element);

            var instance = new GameObject(prefabName);
            var trail = instance.AddComponent<TrailRenderer>();
            trail.sharedMaterial = feedback.TrailMaterial;
            trail.time = 0.28f;
            trail.minVertexDistance = 0.08f;
            trail.widthCurve = AnimationCurve.EaseInOut(0f, width, 1f, 0.05f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.Lerp(color, Color.white, 0.6f), 0f), new GradientColorKey(color, 0.45f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            return prefab;
        }

        private static Color MonsterVfxColor(GameElement element)
        {
            switch (element)
            {
                case GameElement.Fire: return new Color(1f, 0.42f, 0.1f);
                case GameElement.Wood: return new Color(0.45f, 0.95f, 0.3f);
                default: return new Color(1f, 0.78f, 0.35f);
            }
        }

        // ---------------- Animator ----------------

        private static void AddSkillState(string monster, string modelPath, string clipName)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{MonsterAnimationFolder}/{monster}_Animator.controller");
            AddSkillState(controller, LoadClip(modelPath, clipName));
            ConfigureSkillAnimation($"{monster}_AnimConfig");
        }

        /// <summary>
        /// Thêm state skill trùng tên trigger (HeroAnimatorController dựa vào đó để đánh thường không cắt ngang skill)
        /// và tốc độ theo ActionSpeed cho pha tụ lực.
        /// </summary>
        private static void AddSkillState(AnimatorController controller, AnimationClip clip)
        {
            if (controller.parameters.All(parameter => parameter.name != SkillTrigger1))
            {
                controller.AddParameter(SkillTrigger1, AnimatorControllerParameterType.Trigger);
            }
            if (controller.parameters.All(parameter => parameter.name != "ActionSpeed"))
            {
                controller.AddParameter(new AnimatorControllerParameter
                {
                    name = "ActionSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f
                });
            }

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState skill = machine.states.Select(child => child.state).FirstOrDefault(state => state.name == SkillTrigger1);
            if (skill == null)
            {
                skill = AddState(machine, SkillTrigger1, clip, new Vector3(600f, 100f));
                AddExitTransition(skill, machine.states.Select(child => child.state).First(state => state.name == "Idle"));
                AddAnyStateTrigger(machine, skill, SkillTrigger1, 0.08f);
            }
            skill.motion = clip;
            skill.speedParameterActive = true;
            skill.speedParameter = "ActionSpeed";
            EditorUtility.SetDirty(controller);
        }

        private static HeroAnimationConfig ConfigureSkillAnimation(string configName)
        {
            var config = GetOrCreate<HeroAnimationConfig>($"{MonsterAnimationFolder}/{configName}.asset");
            config.SkillAnims = new List<string> { SkillTrigger1 };
            EditorUtility.SetDirty(config);
            return config;
        }

        private static AnimationClip LoadClip(string modelPath, string clipName)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().FirstOrDefault(candidate => candidate.name == clipName);
            if (clip == null) Debug.LogError($"[Content] {modelPath} không có clip {clipName}.");
            return clip;
        }

        private static AnimatorState AddState(AnimatorStateMachine machine, string stateName, AnimationClip clip, Vector3 position)
        {
            AnimatorState state = machine.AddState(stateName, position);
            state.motion = clip;
            return state;
        }

        private static AnimatorStateTransition AddTransition(AnimatorState from, AnimatorState to, float duration)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = duration;
            return transition;
        }

        private static void AddExitTransition(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = 0.92f;
            transition.duration = 0.12f;
        }

        private static void AddAnyStateTrigger(AnimatorStateMachine machine, AnimatorState to, string trigger, float duration)
        {
            AnimatorStateTransition transition = machine.AddAnyStateTransition(to);
            transition.hasExitTime = false;
            transition.duration = duration;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }
    }
}
