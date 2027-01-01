using System.Collections.Generic;
using System.Linq;
using Game.Combat.Abilities.Effects;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor.Combat
{
    /// <summary>
    /// Dựng mesh, vật liệu và prefab VFX riêng cho kỹ năng hero: gai rễ, lồng rễ, cột đá, tường đá, khiên nước, vùng mưa.
    /// Prefab được ghi đè theo đường dẫn cũ nên GUID không đổi.
    /// </summary>
    public static partial class CombatContentBuilder
    {
        private const string SkillVfxFolder = CombatPrefabFolder + "/SkillVFX";
        private const string SkillArtFolder = "Assets/_Project/02_Art/3D/SkillVFX";
        private const string SkillMeshPath = SkillArtFolder + "/SkillMeshes.fbx";
        private const string SkillPalettePath = SkillArtFolder + "/T_SkillPalette.png";
        /// <summary>Các cột màu trong T_SkillPalette, v chạy từ tối tới sáng.</summary>
        private const int PaletteColumns = 8;
        private const int PaletteBark = 0;
        private const int PaletteLeaf = 2;

        private const string StoneWallModelPath = "Assets/_Project/02_Art/3D/MainCharacters/Earth/Earth_000/earth_skill_2.fbx";
        private const string StoneWallCollapseClip = "Scene";
        private const float StoneWallScale = 1.35f;

        #region --- Gai rễ (Mộc) ---

        private static List<EruptingSpike> BuildThornSpikes()
        {
            float[] heights = { 1.45f, 1.25f, 1.6f };
            var spikes = new List<EruptingSpike>();
            for (int i = 0; i < heights.Length; i++)
            {
                bool hasDust = i == 0;
                spikes.Add(BuildSpikePrefab($"ThornSpike_{i}", heights[i], spike =>
                {
                    spike.FindProperty("ending").enumValueIndex = 0;
                    spike.FindProperty("riseDuration").floatValue = 0.14f;
                    spike.FindProperty("overshoot").floatValue = 2f;
                    spike.FindProperty("holdDuration").floatValue = 0.6f;
                    spike.FindProperty("endDuration").floatValue = 0.4f;
                    spike.FindProperty("eruptVfx").objectReferenceValue = hasDust ? LoadVfx("GibletExplodeDirt") : null;
                    spike.FindProperty("eruptVfxScale").floatValue = 0.35f;
                }));
            }
            return spikes;
        }

        private static GameObject BuildRootCage()
        {
            var root = new GameObject("RootCage");
            var vines = new List<Transform>();
            for (int i = 0; i < 4; i++) vines.Add(AddSkillMesh(root.transform, $"RootCage_{i}", PaletteMaterial()));

            AddVfxChild(root.transform, "MagicAuraGreen", Vector3.up * 0.05f, 0.55f);

            var serialized = new SerializedObject(root.AddComponent<RootCageVisual>());
            AssignList(serialized.FindProperty("roots"), vines);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SaveSkillPrefab(root);
        }

        #endregion

        #region --- Cột đá, tường đá (Thổ) ---

        private static List<EruptingSpike> BuildRockPillars(bool isSmall)
        {
            GameObject debris = BuildRockDebris();
            var pillars = new List<EruptingSpike>();

            for (int i = 0; i < 2; i++)
            {
                if (isSmall)
                {
                    pillars.Add(BuildSpikePrefab($"RockShard_{i}", 0.95f, ConfigureRockShard));
                    continue;
                }

                pillars.Add(BuildSpikePrefab($"RockPillar_{i}", 2.4f, spike =>
                {
                    spike.FindProperty("ending").enumValueIndex = 1;
                    spike.FindProperty("riseDuration").floatValue = 0.17f;
                    spike.FindProperty("overshoot").floatValue = 1.5f;
                    spike.FindProperty("holdDuration").floatValue = 0.75f;
                    spike.FindProperty("endDuration").floatValue = 0.45f;
                    spike.FindProperty("crackShake").floatValue = 0.05f;
                    spike.FindProperty("eruptVfx").objectReferenceValue = LoadVfx("GibletExplodeDirt");
                    spike.FindProperty("eruptVfxScale").floatValue = 0.9f;
                    spike.FindProperty("shatterVfx").objectReferenceValue = debris;
                    spike.FindProperty("shatterVfxScale").floatValue = 1f;
                }));
            }
            return pillars;
        }

        /// <summary>Mảnh đá nhỏ trồi lên rồi rút xuống, dùng chung cho Thổ, cú dập của Kim và đá núi lửa của boss.</summary>
        private static void ConfigureRockShard(SerializedObject spike)
        {
            spike.FindProperty("ending").enumValueIndex = 0;
            spike.FindProperty("riseDuration").floatValue = 0.14f;
            spike.FindProperty("overshoot").floatValue = 1.5f;
            spike.FindProperty("holdDuration").floatValue = 0.85f;
            spike.FindProperty("endDuration").floatValue = 0.45f;
        }

        /// <summary>Mảnh đá thật (mesh) văng ra rồi nảy trên mặt đất, kèm bụi.</summary>
        private static GameObject BuildRockDebris()
        {
            var root = new GameObject("RockDebris");
            var particles = root.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = particles.main;
            main.duration = 1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.42f);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.45f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.RotationOverLifetimeModule rotation = particles.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = rotation.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

            ParticleSystem.CollisionModule collision = particles.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.collidesWith = LayerMask.GetMask("Ground", "Default");
            collision.bounce = 0.35f;
            collision.dampen = 0.35f;
            collision.radiusScale = 0.5f;

            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f)));

            var particleRenderer = root.GetComponent<ParticleSystemRenderer>();
            particleRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            particleRenderer.SetMeshes(new[] { SkillMesh("RockChunk_0"), SkillMesh("RockChunk_1"), SkillMesh("RockChunk_2") });
            particleRenderer.alignment = ParticleSystemRenderSpace.World;
            particleRenderer.sharedMaterial = PaletteMaterial();

            AddVfxChild(root.transform, "DustDirtyPoofSoft", Vector3.zero, 1.6f);
            return SaveSkillPrefab(root);
        }

        /// <summary>Ghép model tường có sẵn (64 viên đá rời, kèm clip sập) vào prefab tường đang dùng.</summary>
        private static StoneWallStructure BuildWallPrefab()
        {
            var wall = new GameObject("StoneWall");

            var body = wall.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var trigger = wall.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = Vector3.up * 1.5f;
            trigger.size = new Vector3(5.4f, 3.4f, 1.4f);

            var solid = new GameObject("Solid");
            solid.transform.SetParent(wall.transform, false);
            var solidCollider = solid.AddComponent<BoxCollider>();
            solidCollider.center = Vector3.up * 1.5f;
            solidCollider.size = new Vector3(5f, 3f, 0.8f);

            // Lớp bọc giữ tỉ lệ, clip và script chỉ dời các viên đá bên trong.
            var scaler = new GameObject("Model");
            scaler.transform.SetParent(wall.transform, false);
            scaler.transform.localScale = Vector3.one * StoneWallScale;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(StoneWallModelPath), scaler.transform);
            var animator = model.TryGetComponent(out Animator existing) ? existing : model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Đá xám xanh, khe nứt phát sáng cyan: cùng tông với thân Golem của hero Thổ.
            Material stone = StoneMaterial("Mat_WallStone", new Color(0.33f, 0.42f, 0.4f));
            Material darkStone = StoneMaterial("Mat_WallStoneDark", new Color(0.24f, 0.31f, 0.31f));
            foreach (Renderer piece in model.GetComponentsInChildren<Renderer>())
            {
                piece.sharedMaterial = piece.name.StartsWith("Main_Stone") ? stone : darkStone;
            }

            Renderer core = model.GetComponentsInChildren<Renderer>().First(renderer => renderer.name == "Wall_Core_Fill");
            core.sharedMaterial = CreviceMaterial();

            AnimationClip collapse = AssetDatabase.LoadAllAssetsAtPath(StoneWallModelPath).OfType<AnimationClip>()
                .First(clip => clip.name == StoneWallCollapseClip);

            var serialized = new SerializedObject(wall.AddComponent<StoneWallStructure>());
            serialized.FindProperty("visual").objectReferenceValue = model.transform;
            serialized.FindProperty("animator").objectReferenceValue = animator;
            serialized.FindProperty("collapseClip").objectReferenceValue = collapse;
            serialized.FindProperty("coreRenderer").objectReferenceValue = core;
            serialized.FindProperty("solidCollider").objectReferenceValue = solidCollider;
            serialized.FindProperty("height").floatValue = 2.2f;
            serialized.FindProperty("collapseClipStart").floatValue = 2.95f;
            serialized.FindProperty("halfWidth").floatValue = 2.7f;
            serialized.FindProperty("riseVfx").objectReferenceValue = LoadVfx("HitDustExplosion");
            serialized.FindProperty("riseVfxScale").floatValue = 1.8f;
            serialized.FindProperty("blockVfx").objectReferenceValue = BuildRockDebris();
            serialized.FindProperty("blockVfxScale").floatValue = 0.5f;
            serialized.FindProperty("collapseVfx").objectReferenceValue = LoadVfx("HitDustExplosion");
            serialized.FindProperty("collapseVfxScale").floatValue = 2f;
            serialized.FindProperty("collapseSoundKey").stringValue = "status_petrify_break";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab<StoneWallStructure>(wall, $"{CombatPrefabFolder}/StoneWall.prefab");
        }

        #endregion

        #region --- Lưỡi kiếm khí (Kim) ---

        /// <summary>Hai lớp lưỡi liềm lệch nhau, lớp ngoài sáng, lớp trong mờ hơn. Bay thì giữ nguyên tới hết quãng đường.</summary>
        private static GameObject BuildSlash(string prefabName, float revealDuration, float holdDuration, float fadeDuration)
        {
            var root = new GameObject(prefabName);
            Material material = ShaderMaterial("Mat_GoldSlash", "Game/SkillVFX/FlowRibbon");
            material.SetColor("_CoreColor", new Color(1.7f, 1.3f, 0.55f, 1f));
            material.SetColor("_EdgeColor", new Color(1.7f, 0.78f, 0.08f, 1f));
            material.SetFloat("_EdgeSharpness", 4f);
            material.SetFloat("_BodyAlpha", 0.55f);
            EditorUtility.SetDirty(material);

            Transform outer = AddSkillMesh(root.transform, "SlashCrescent", material);
            Transform inner = AddSkillMesh(root.transform, "SlashCrescent", material);
            inner.name = "SlashCrescent_Inner";
            inner.localScale = new Vector3(0.86f, 1f, 0.8f);
            inner.localPosition = new Vector3(0f, 0.05f, -0.1f);

            var blades = new Renderer[] { outer.GetComponent<Renderer>(), inner.GetComponent<Renderer>() };
            foreach (Renderer blade in blades) DisableShadows(blade);

            var serialized = new SerializedObject(root.AddComponent<SlashVisual>());
            AssignList(serialized.FindProperty("blades"), blades);
            serialized.FindProperty("revealDuration").floatValue = revealDuration;
            serialized.FindProperty("holdDuration").floatValue = holdDuration;
            serialized.FindProperty("fadeDuration").floatValue = fadeDuration;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SaveSkillPrefab(root);
        }

        #endregion

        #region --- Khiên nước, vùng mưa (Thủy) ---

        private static GameObject BuildWaterShield()
        {
            var root = new GameObject("WaterShield");

            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(shell.GetComponent<Collider>());
            shell.name = "Shell";
            shell.transform.SetParent(root.transform, false);
            shell.transform.localScale = new Vector3(1.9f, 2.5f, 1.9f);
            var shellRenderer = shell.GetComponent<MeshRenderer>();
            shellRenderer.sharedMaterial = ShaderMaterial("Mat_WaterShield", "Game/SkillVFX/WaterShield");
            DisableShadows(shellRenderer);

            Transform swirl = AddSkillMesh(root.transform, "WaterSwirl", WaterStreamMaterial());
            swirl.localScale = new Vector3(0.98f, 1.22f, 0.98f);
            DisableShadows(swirl.GetComponent<Renderer>());
            swirl.gameObject.AddComponent<Spin>();

            AddOrbitingDroplets(root.transform);
            AddVfxChild(root.transform, "WaterRainRipples", Vector3.down * 0.95f, 0.5f);

            var serialized = new SerializedObject(root.AddComponent<WaterShieldVisual>());
            serialized.FindProperty("shell").objectReferenceValue = shellRenderer;
            serialized.FindProperty("swirl").objectReferenceValue = swirl.GetComponent<Renderer>();
            serialized.FindProperty("splashVfx").objectReferenceValue = LoadVfx("WaterExplosionRound");
            serialized.FindProperty("splashScale").floatValue = 0.9f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SaveSkillPrefab(root);
        }

        /// <summary>Giọt nước bay vòng quanh thân, để lớp khiên luôn chuyển động dù nhìn từ xa.</summary>
        private static void AddOrbitingDroplets(Transform parent)
        {
            var droplets = new GameObject("Droplets");
            droplets.transform.SetParent(parent, false);
            var particles = droplets.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = particles.main;
            main.duration = 1f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.88f, 1f), Color.white);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 60;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 32f;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.05f;
            shape.radiusThickness = 0.1f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.position = Vector3.down * 0.5f;

            ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.orbitalY = 5f;
            velocity.y = 0.9f;

            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));

            var particleRenderer = droplets.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = LoadVfx("RainMedium").GetComponent<ParticleSystemRenderer>().sharedMaterial;
            DisableShadows(particleRenderer);
        }

        /// <summary>Mây tụ trước, sau rainDelay giây thì mưa rơi, gợn sóng và vũng nước hiện trên đất.</summary>
        private static GameObject BuildRainfall(float radius, float rainDelay)
        {
            // Đủ cao để ở góc nhìn Auto (camera cao 10m) mây nằm sát mép trên màn hình, không che hero và quái.
            const float cloudHeight = 8f;
            var root = new GameObject("Rainfall");

            AddClouds(root.transform, cloudHeight, radius);

            GameObject rain = AddVfxChild(root.transform, "RainMedium", Vector3.up * (cloudHeight - 0.3f), radius / 2.2f);
            DelayStart(rain, rainDelay);
            ParticleSystem rainParticles = rain.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule rainMain = rainParticles.main;
            // Hạt gốc rất mảnh và mờ, trên nền cỏ sáng của map gần như không thấy.
            rainMain.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.036f);
            rainMain.maxParticles = 600;
            rainMain.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.86f, 1f, 0.9f), new Color(0.92f, 0.98f, 1f, 0.95f));
            ParticleSystem.EmissionModule rainEmission = rainParticles.emission;
            rainEmission.rateOverTime = 260f;

            GameObject ripples = AddVfxChild(root.transform, "WaterRainRipples", Vector3.up * 0.1f, radius / 2f);
            DelayStart(ripples, rainDelay + 0.2f);

            GameObject puddle = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(puddle.GetComponent<Collider>());
            puddle.name = "Puddles";
            puddle.transform.SetParent(root.transform, false);
            puddle.transform.localPosition = Vector3.up * 0.06f;
            puddle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            puddle.transform.localScale = Vector3.one * (radius * 2.1f);
            var surface = puddle.GetComponent<MeshRenderer>();
            Material puddleMaterial = ShaderMaterial("Mat_RainPuddle", "Game/SkillVFX/RainPuddle");
            puddleMaterial.SetFloat("_PuddleCoverage", 0.42f);
            puddleMaterial.SetColor("_WaterColor", new Color(0.3f, 0.62f, 0.86f, 0.5f));
            EditorUtility.SetDirty(puddleMaterial);
            surface.sharedMaterial = puddleMaterial;
            DisableShadows(surface);

            var serialized = new SerializedObject(puddle.AddComponent<GroundSurfaceVisual>());
            serialized.FindProperty("surface").objectReferenceValue = surface;
            serialized.FindProperty("startDelay").floatValue = rainDelay;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SaveSkillPrefab(root);
        }

        private static void AddClouds(Transform parent, float height, float radius)
        {
            var clouds = new GameObject("Clouds");
            clouds.transform.SetParent(parent, false);
            clouds.transform.localPosition = Vector3.up * height;

            var puffs = new List<Transform>();
            const int outerCount = 6;
            for (int i = 0; i <= outerCount; i++)
            {
                Transform puff = AddSkillMesh(clouds.transform, $"RainCloud_{i % 2}", PaletteMaterial());
                puff.name = $"Cloud_{i}";
                bool isCenter = i == 0;
                float angle = i * Mathf.PI * 2f / outerCount;
                puff.localPosition = isCenter
                    ? Vector3.up * 0.25f
                    : new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius * 0.62f) + Vector3.up * (i % 3 * 0.15f);
                puff.localRotation = Quaternion.Euler(0f, i * 77f, 0f);
                puff.localScale = Vector3.one * (radius * (isCenter ? 0.42f : 0.3f + 0.03f * (i % 3)));
                puff.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                puffs.Add(puff);
            }

            var serialized = new SerializedObject(clouds.AddComponent<CloudPuffVisual>());
            AssignList(serialized.FindProperty("puffs"), puffs);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material WaterStreamMaterial()
        {
            Material material = ShaderMaterial("Mat_WaterStream", "Game/SkillVFX/FlowRibbon");
            material.SetColor("_CoreColor", new Color(0.85f, 0.98f, 1f, 0.75f));
            material.SetColor("_EdgeColor", new Color(0.16f, 0.58f, 1f, 0.5f));
            material.SetFloat("_OuterEdge", 0f);
            material.SetFloat("_EdgeSharpness", 3f);
            material.SetFloat("_BodyAlpha", 0.45f);
            material.SetFloat("_ScrollSpeed", 1.6f);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void DelayStart(GameObject vfx, float delay)
        {
            foreach (ParticleSystem particles in vfx.GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.MainModule main = particles.main;
                main.prewarm = false;
                main.startDelay = delay;
            }
        }

        #endregion

        #region --- Mesh từ Blender ---

        /// <summary>Mesh kỹ năng dựng trong VFX_SKILL.blend, xuất chung một FBX. Mọi mesh tô màu bằng một bảng màu T_SkillPalette.</summary>
        private static Mesh SkillMesh(string meshName)
        {
            ImportSkillArt();
            return AssetDatabase.LoadAllAssetsAtPath(SkillMeshPath).OfType<Mesh>().First(mesh => mesh.name == meshName);
        }

        private static void ImportSkillArt()
        {
            var model = (ModelImporter)AssetImporter.GetAtPath(SkillMeshPath);
            if (model.materialImportMode != ModelImporterMaterialImportMode.None || model.animationType != ModelImporterAnimationType.None || !model.isReadable)
            {
                model.materialImportMode = ModelImporterMaterialImportMode.None;
                model.animationType = ModelImporterAnimationType.None;
                model.importAnimation = false;
                // Hạt dạng mesh cần đọc được mesh.
                model.isReadable = true;
                model.SaveAndReimport();
            }

            var palette = (TextureImporter)AssetImporter.GetAtPath(SkillPalettePath);
            if (!palette.mipmapEnabled && palette.textureCompression == TextureImporterCompression.Uncompressed) return;

            palette.mipmapEnabled = false;
            palette.wrapMode = TextureWrapMode.Clamp;
            palette.textureCompression = TextureImporterCompression.Uncompressed;
            palette.SaveAndReimport();
        }

        private static Material PaletteMaterial()
        {
            Material material = ShaderMaterial("Mat_SkillPalette", "Elementia/ToonLit");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SkillPalettePath));
            material.SetFloat("_Toonness", 0.35f);
            EditorUtility.SetDirty(material);
            return material;
        }

        #endregion

        #region --- Prefab, vật liệu ---

        private static EruptingSpike BuildSpikePrefab(string meshName, float height, System.Action<SerializedObject> configure)
        {
            var root = new GameObject(meshName);
            root.AddComponent<MeshFilter>().sharedMesh = SkillMesh(meshName);
            root.AddComponent<MeshRenderer>().sharedMaterial = PaletteMaterial();

            var serialized = new SerializedObject(root.AddComponent<EruptingSpike>());
            serialized.FindProperty("height").floatValue = height;
            configure(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SaveSkillPrefab(root).GetComponent<EruptingSpike>();
        }

        private static Transform AddSkillMesh(Transform parent, string meshName, Material material)
        {
            var child = new GameObject(meshName);
            child.transform.SetParent(parent, false);
            child.AddComponent<MeshFilter>().sharedMesh = SkillMesh(meshName);
            child.AddComponent<MeshRenderer>().sharedMaterial = material;
            return child.transform;
        }

        /// <summary>Lồng một prefab Epic Toon FX vào prefab kỹ năng, giữ góc xoay gốc của nó.</summary>
        private static GameObject AddVfxChild(Transform parent, string vfxName, Vector3 position, float scale)
        {
            GameObject source = LoadVfx(vfxName);
            var child = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            child.transform.localPosition = position;
            child.transform.localRotation = source.transform.rotation;
            child.transform.localScale = source.transform.localScale * scale;
            return child;
        }

        private static GameObject SaveSkillPrefab(GameObject source)
        {
            EnsureFolder(SkillVfxFolder);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(source, $"{SkillVfxFolder}/{source.name}.prefab");
            Object.DestroyImmediate(source);
            return prefab;
        }

        private static Material ShaderMaterial(string materialName, string shaderName)
        {
            string path = $"{SkillVfxFolder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            EnsureFolder(SkillVfxFolder);
            material = new Material(Shader.Find(shaderName));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material StoneMaterial(string materialName, Color color)
        {
            Material material = ShaderMaterial(materialName, "Elementia/ToonLit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Toonness", 0.35f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreviceMaterial()
        {
            Material material = ShaderMaterial("Mat_WallCrevice", "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", new Color(0.1f, 0.08f, 0.1f));
            material.SetFloat("_Smoothness", 0f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material SwordGlowMaterial()
        {
            Material material = ShaderMaterial("Mat_SwordGlow", "Game/Feedback/FresnelGlow");
            material.SetColor("_BaseColor", new Color(1f, 0.78f, 0.2f, 1f));
            material.SetFloat("_Power", 1.2f);
            material.SetFloat("_Intensity", 2.4f);
            material.SetFloat("_InnerAlpha", 0.45f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void DisableShadows(Renderer target)
        {
            target.shadowCastingMode = ShadowCastingMode.Off;
            target.receiveShadows = false;
        }

        #endregion
    }
}
