using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Game.VFXs.Editor
{
    /// <summary>
    /// Sinh texture, material, prefab và scene preview cho sóng lướt của Mermaid.
    /// Chạy lại từ menu Tools/VFX sẽ ghi đè các asset sinh ra (giữ nguyên GUID).
    /// </summary>
    public static class MermaidWaterSurfBuilder
    {
        private const string WaterDir = "Assets/_Project/02_Art/3D/MainCharacters/Water";
        private const string Dir = WaterDir + "/VFX";
        private const string ModelPath = WaterDir + "/Water_000/0313_Water_Rig_Anim.fbx";
        private const string PrefabPath = Dir + "/Prefabs/MermaidWaterSurf_VFX.prefab";
        private const string ScenePath = Dir + "/Preview/MermaidWaterSurf_Preview.unity";
        private const string HeroPrefabPath = "Assets/_Project/02_Prefabs/Hero/Hero_Water_000.prefab";
        private const string VfxName = "MermaidWaterSurf_VFX";
        private const string TailBone = "DEF-TAIL.001";

        private delegate Color Painter(float x, float y);

        [MenuItem("Tools/VFX/Mermaid Water Surf/Rebuild Prefab")]
        public static void Build()
        {
            foreach (string folder in new[] { "Textures", "Materials", "Prefabs" })
            {
                if (!AssetDatabase.IsValidFolder($"{Dir}/{folder}")) AssetDatabase.CreateFolder(Dir, folder);
            }

            Texture2D noise = SaveTexture("T_WaterSurf_Noise", BuildNoise(256), true);
            Texture2D drop = SaveTexture("T_WaterSurf_Drop", Paint(128, PaintDrop), false);
            Texture2D bubble = SaveTexture("T_WaterSurf_Bubble", Paint(128, PaintBubble), false);
            Texture2D foam = SaveTexture("T_WaterSurf_Foam", Paint(128, PaintFoam), false);

            Material wave = GetMaterial("M_WaterSurf_Wave", "Game/VFX/WaterSurfWave");
            wave.SetTexture("_NoiseTex", noise);
            Material ribbon = GetMaterial("M_WaterSurf_Ribbon", "Game/VFX/WaterSurfRibbon");
            ribbon.SetTexture("_NoiseTex", noise);
            Material ripple = GetMaterial("M_WaterSurf_Ripple", "Game/VFX/WaterSurfRipple");
            ripple.SetTexture("_NoiseTex", noise);

            Material dropMaterial = GetMaterial("M_WaterSurf_Drop", "Game/VFX/WaterSurfParticle");
            dropMaterial.SetTexture("_BaseMap", drop);
            dropMaterial.SetFloat("_BodyOpacity", 0.78f);
            Material bubbleMaterial = GetMaterial("M_WaterSurf_Bubble", "Game/VFX/WaterSurfParticle");
            bubbleMaterial.SetTexture("_BaseMap", bubble);
            bubbleMaterial.SetFloat("_BodyOpacity", 0.34f);
            Material foamMaterial = GetMaterial("M_WaterSurf_Foam", "Game/VFX/WaterSurfParticle");
            foamMaterial.SetTexture("_BaseMap", foam);
            foamMaterial.SetFloat("_BodyOpacity", 0.85f);

            // Sửa prefab tại chỗ để không đổi fileID, tránh làm đứt liên kết của instance đã gắn vào hero.
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject(VfxName);
            try
            {
                Transform waveRoot = Child(root.transform, "Wave");
                MeshFilter waveMesh = MeshLayer(waveRoot, "Main_Wave", wave);
                MeshFilter ribbonMesh = MeshLayer(waveRoot, "Water_Ribbons", ribbon);

                MeshFilter rippleMesh = MeshLayer(root.transform, "Ripple", ripple);
                rippleMesh.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                rippleMesh.transform.localPosition = new Vector3(0f, 0.03f, -0.55f);
                rippleMesh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                rippleMesh.transform.localScale = new Vector3(3.6f, 4.4f, 1f);

                Transform particles = Child(root.transform, "Particles");
                var layers = new[]
                {
                    Droplets(particles, dropMaterial),
                    LargeDrops(particles, dropMaterial),
                    Foam(particles, foamMaterial),
                    BowSpray(particles, dropMaterial),
                    Bubbles(particles, bubbleMaterial)
                };

                if (!root.TryGetComponent(out MermaidWaterSurfVFX controller)) controller = root.AddComponent<MermaidWaterSurfVFX>();
                controller.SetReferences(waveRoot, waveMesh, ribbonMesh, rippleMesh.GetComponent<Renderer>(), layers);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/VFX/Mermaid Water Surf/Attach To Hero Prefab")]
        public static void AttachToHeroPrefab()
        {
            GameObject hero = PrefabUtility.LoadPrefabContents(HeroPrefabPath);
            try
            {
                Attach(hero.transform);
                PrefabUtility.SaveAsPrefabAsset(hero, HeroPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(hero);
            }
        }

        /// <summary>Gắn VFX vào transform gốc của nhân vật; nếu đã có thì giữ nguyên instance cũ.</summary>
        public static MermaidWaterSurfVFX Attach(Transform characterRoot)
        {
            Transform existing = characterRoot.Find(VfxName);
            if (existing != null) return existing.GetComponent<MermaidWaterSurfVFX>();

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, characterRoot);
            var vfx = instance.GetComponent<MermaidWaterSurfVFX>();
            foreach (Transform bone in characterRoot.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == TailBone) vfx.TailBone = bone;
            }
            if (vfx.TailBone == null) Debug.LogWarning($"Không tìm thấy xương '{TailBone}', sóng sẽ không nhấp nhô theo đuôi.", characterRoot);
            PrefabUtility.RecordPrefabInstancePropertyModifications(vfx);
            return vfx;
        }

        [MenuItem("Tools/VFX/Mermaid Water Surf/Rebuild Preview Scene")]
        public static void BuildPreviewScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Dựng lại đúng tư thế của hero trong game: cùng scale, độ cao, material và animator.
            var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefabPath);
            Animator heroAnimator = hero.GetComponentInChildren<Animator>(true);
            var character = new GameObject("Mermaid_Character");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), character.transform);
            model.transform.localPosition = heroAnimator.transform.position;
            model.transform.localRotation = heroAnimator.transform.rotation;
            model.transform.localScale = heroAnimator.transform.lossyScale;
            foreach (Renderer source in heroAnimator.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Renderer target in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (target.name == source.name) target.sharedMaterials = source.sharedMaterials;
                }
            }
            if (!model.TryGetComponent(out Animator animator)) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = heroAnimator.runtimeAnimatorController;
            animator.applyRootMotion = false;
            MermaidWaterSurfVFX vfx = Attach(character.transform);

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = new Color(1f, 0.97f, 0.94f);
            light.transform.rotation = Quaternion.Euler(42f, 60f, 0f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = Vector3.one * 6f;
            Material groundMaterial = GetMaterial("M_Preview_WaterGround", "Universal Render Pipeline/Lit");
            groundMaterial.SetColor("_BaseColor", new Color(0.055f, 0.06f, 0.085f));
            groundMaterial.SetFloat("_Smoothness", 0.1f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;

            var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.045f, 0.047f, 0.065f);
            camera.fieldOfView = 32f;
            camera.nearClipPlane = 0.05f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = BuildProfile();

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.38f, 0.48f);
            RenderSettings.skybox = null;

            var preview = new GameObject("Preview_Controls").AddComponent<MermaidWaterSurfPreview>();
            preview.SetReferences(character.transform, animator, vfx, camera);
            preview.ApplyCamera();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static VolumeProfile BuildProfile()
        {
            string path = Dir + "/Preview/MermaidWaterSurf_PreviewProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 0.95f;
            bloom.intensity.value = 0.55f;
            bloom.scatter.value = 0.6f;
            AssetDatabase.AddObjectToAsset(bloom, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ---------------------------------------------------------------- Particles

        private static MermaidWaterSurfVFX.Layer Droplets(Transform parent, Material material)
        {
            ParticleSystem system = NewSystem(parent, "Splash_Droplets", material, 120, 1);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 2.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.016f, 0.045f);
            main.gravityModifier = 0.55f;
            CrestShape(system, 0.35f);
            Inherit(system, 0.35f);
            SizeCurve(system, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.15f)));
            Fade(system, 0f, 0.05f, 0.75f);
            Stretch(system, 1.3f, 0.02f);
            return new MermaidWaterSurfVFX.Layer { system = system, baseRate = 46f, rateResponse = 1.4f, speedResponse = 0.8f, emitFromCrest = true };
        }

        private static MermaidWaterSurfVFX.Layer LargeDrops(Transform parent, Material material)
        {
            ParticleSystem system = NewSystem(parent, "Splash_LargeDrops", material, 30, 2);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
            main.gravityModifier = 0.28f;
            CrestShape(system, 0.25f);
            Inherit(system, 0.45f);
            SizeCurve(system, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.2f, 1f), new Keyframe(0.7f, 0.85f), new Keyframe(1f, 0f)));
            Fade(system, 0f, 0.08f, 0.8f);
            Stretch(system, 1.15f, 0.045f);
            return new MermaidWaterSurfVFX.Layer { system = system, baseRate = 8f, rateResponse = 1.2f, speedResponse = 0.7f, emitFromCrest = true };
        }

        private static MermaidWaterSurfVFX.Layer Foam(Transform parent, Material material)
        {
            ParticleSystem system = NewSystem(parent, "Foam_Flecks", material, 60, 0);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.055f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            // Bọt trắng nằm dọc chân sóng, sát mặt nước.
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 0.07f, -0.2f);
            shape.scale = new Vector3(1.2f, 0.05f, 1.7f);
            shape.randomDirectionAmount = 1f;
            Inherit(system, 0.15f);
            SizeCurve(system, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.5f)));
            Fade(system, 0f, 0.15f, 0.4f);
            return new MermaidWaterSurfVFX.Layer { system = system, baseRate = 20f, rateResponse = 1f, speedResponse = 0.5f };
        }

        private static MermaidWaterSurfVFX.Layer BowSpray(Transform parent, Material material)
        {
            ParticleSystem system = NewSystem(parent, "Bow_Spray", material, 40, 1);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.05f);
            main.gravityModifier = 0.6f;
            // Tia nhỏ rẽ hai bên nơi mũi sóng cắt mặt nước.
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 48f;
            shape.radius = 0.08f;
            shape.position = new Vector3(0f, 0.06f, 0.76f);
            shape.rotation = new Vector3(-72f, 0f, 0f);
            Inherit(system, 0.6f);
            SizeCurve(system, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));
            Fade(system, 0f, 0.05f, 0.7f);
            Stretch(system, 1.2f, 0.02f);
            return new MermaidWaterSurfVFX.Layer { system = system, baseRate = 18f, rateResponse = 1.5f, speedResponse = 1f };
        }

        private static MermaidWaterSurfVFX.Layer Bubbles(Transform parent, Material material)
        {
            ParticleSystem system = NewSystem(parent, "Bubbles", material, 40, 3);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            // Đa số nhỏ, thỉnh thoảng một quả lớn.
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f,
                new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(1f, 0.28f)),
                new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.75f, 0.6f), new Keyframe(1f, 1f)));
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 0.55f, -1.0f);
            shape.scale = new Vector3(1.5f, 0.9f, 1.5f);
            shape.randomDirectionAmount = 1f;
            Inherit(system, 0.45f);
            // Nước cản: mất đà nhanh, không trôi vượt lên trước khi nhân vật dừng.
            var drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0.35f;
            drag.dampen = 0.12f;

            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.12f, 0.42f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.16f;
            noise.frequency = 0.9f;
            noise.scrollSpeed = 0.3f;

            // Phồng nhẹ rồi "bốp" ở cuối đời.
            SizeCurve(system, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.14f, 1f), new Keyframe(0.9f, 1.05f), new Keyframe(1f, 1.35f)));
            Fade(system, 0f, 0.1f, 0.88f);
            return new MermaidWaterSurfVFX.Layer { system = system, baseRate = 8f, rateResponse = 0.6f, speedResponse = 0.2f, isBubble = true };
        }

        private static ParticleSystem NewSystem(Transform parent, string name, Material material, int max, int order)
        {
            Transform child = Child(parent, name);
            if (!child.TryGetComponent(out ParticleSystem system)) system = child.gameObject.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.duration = 2f;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            // Vận tốc tính theo transform vì nhân vật di chuyển bằng CharacterController.
            main.emitterVelocityMode = ParticleSystemEmitterVelocityMode.Transform;
            main.startColor = Color.white;

            // Controller bật tốc độ phun khi nhân vật di chuyển.
            var emission = system.emission;
            emission.rateOverTime = 0f;

            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingOrder = order;
            renderer.maxParticleSize = 1f;
            DisableLighting(renderer);
            return system;
        }

        private static void CrestShape(ParticleSystem system, float randomDirection)
        {
            // Mesh thật do controller sinh lúc chạy, theo đúng hình dáng sóng hiện tại.
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Mesh;
            shape.meshShapeType = ParticleSystemMeshShapeType.Vertex;
            shape.randomDirectionAmount = randomDirection;
            shape.randomPositionAmount = 0.04f;
        }

        private static void Inherit(ParticleSystem system, float amount)
        {
            var inherit = system.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = amount;
        }

        private static void SizeCurve(ParticleSystem system, AnimationCurve curve)
        {
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        private static void Fade(ParticleSystem system, float from, float fullAt, float fadeAt)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(from, 0f), new GradientAlphaKey(1f, fullAt), new GradientAlphaKey(1f, fadeAt), new GradientAlphaKey(0f, 1f) });
            var color = system.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }

        private static void Stretch(ParticleSystem system, float length, float velocity)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = length;
            renderer.velocityScale = velocity;
            renderer.cameraVelocityScale = 0f;
        }

        // ---------------------------------------------------------------- Textures

        /// <summary>Noise lặp liền mạch: R và G là vân mềm, B là sợi nước mảnh.</summary>
        private static Texture2D BuildNoise(int size)
        {
            return Paint(size, (x, y) =>
            {
                float r = Fbm(x, y, 4, 4, 1);
                float g = Fbm(x, y, 6, 3, 2);
                // Sợi nước: gân của noise kéo dài theo trục chảy (x).
                float ridge = 1f - Mathf.Abs(Fbm2(x, y, 3, 9, 3) * 2f - 1f) * 2.6f;
                return new Color(Contrast(r, 1.7f), Contrast(g, 1.7f), Mathf.Clamp01(ridge), 1f);
            });
        }

        private static float Contrast(float value, float amount) => Mathf.Clamp01((value - 0.5f) * amount + 0.5f);

        private static float Fbm(float x, float y, int period, int octaves, int seed)
        {
            float sum = 0f;
            float total = 0f;
            float amplitude = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += TileNoise(x, y, period << i, period << i, seed + i * 17) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
            }
            return sum / total;
        }

        private static float Fbm2(float x, float y, int periodX, int periodY, int seed)
            => TileNoise(x, y, periodX, periodY, seed) * 0.7f + TileNoise(x, y, periodX * 2, periodY * 2, seed + 5) * 0.3f;

        private static float TileNoise(float x, float y, int periodX, int periodY, int seed)
        {
            float fx = x * periodX;
            float fy = y * periodY;
            int ix = Mathf.FloorToInt(fx);
            int iy = Mathf.FloorToInt(fy);
            float tx = fx - ix;
            float ty = fy - iy;
            float sx = tx * tx * tx * (tx * (tx * 6f - 15f) + 10f);
            float sy = ty * ty * ty * (ty * (ty * 6f - 15f) + 10f);
            float a = Mathf.Lerp(Gradient(ix, iy, tx, ty, periodX, periodY, seed), Gradient(ix + 1, iy, tx - 1f, ty, periodX, periodY, seed), sx);
            float b = Mathf.Lerp(Gradient(ix, iy + 1, tx, ty - 1f, periodX, periodY, seed), Gradient(ix + 1, iy + 1, tx - 1f, ty - 1f, periodX, periodY, seed), sx);
            return Mathf.Lerp(a, b, sy) * 0.7f + 0.5f;
        }

        private static float Gradient(int ix, int iy, float dx, float dy, int periodX, int periodY, int seed)
        {
            uint h = (uint)(ix % periodX) * 374761393u + (uint)(iy % periodY) * 668265263u + (uint)seed * 2147483647u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            float angle = (h & 0xFFFF) / 65536f * Mathf.PI * 2f;
            return Mathf.Cos(angle) * dx + Mathf.Sin(angle) * dy;
        }

        // Giọt nước nằm ngang: Stretch Billboard đặt mép trái của texture ở phía trước, nên đầu tròn nằm bên trái.
        private static Color PaintDrop(float x, float y)
        {
            float px = 1f - x * 2f;
            float py = y * 2f - 1f;
            float t = Mathf.InverseLerp(-0.94f, 0.94f, px);
            float radius = 0.58f * Mathf.Pow(Mathf.Clamp01(t), 0.95f) * Mathf.Sqrt(Mathf.Clamp01((1f - t) * 3.4f)) * 1.35f;
            float distance = radius - Mathf.Abs(py);
            float shape = t > 0f && t < 1f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(distance / 0.05f)) : 0f;
            float rim = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((distance - 0.05f) / 0.12f));
            float spot = Blob(px, py, 0.42f, 0.20f, 0.20f, 0.12f);
            return new Color(Mathf.Clamp01(0.5f - py * 0.8f), Mathf.Clamp01(Mathf.Max(rim * 0.75f, spot)), 0f, shape);
        }

        private static Color PaintBubble(float x, float y)
        {
            float px = x * 2f - 1f;
            float py = y * 2f - 1f;
            float r = Mathf.Sqrt(px * px + py * py) / 0.9f;
            float shape = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.95f, 1.02f, r));
            // Viền dày hơn ở góc dưới, đốm sáng ở góc trên trái.
            float side = Mathf.Clamp01(0.55f + (px * 0.5f - py * 0.6f) * 0.6f);
            float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Lerp(0.90f, 0.78f, side), 0.97f, r)) * Mathf.Lerp(0.55f, 1f, side);
            float spot = Blob(px, py, -0.36f, 0.40f, 0.20f, 0.13f);
            float small = Blob(px, py, -0.10f, 0.62f, 0.07f, 0.06f);
            float glow = Mathf.Pow(Mathf.Clamp01(r), 3f);
            return new Color(glow, Mathf.Clamp01(Mathf.Max(rim, Mathf.Max(spot, small))), 0f, shape * Mathf.Lerp(0.55f, 1f, glow));
        }

        private static Color PaintFoam(float x, float y)
        {
            float px = x * 2f - 1f;
            float py = y * 2f - 1f;
            float r = Mathf.Sqrt(px * px + py * py);
            float shape = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.8f - r) / 0.25f));
            return new Color(1f, Mathf.Clamp01(1.1f - r), 0f, shape);
        }

        private static float Blob(float x, float y, float cx, float cy, float rx, float ry)
        {
            float d = Mathf.Sqrt((x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry));
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1.05f, d));
        }

        private static Texture2D Paint(int size, Painter painter)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++) pixels[y * size + x] = painter((x + 0.5f) / size, (y + 0.5f) / size);
            }
            texture.SetPixels(pixels);
            return texture;
        }

        private static Texture2D SaveTexture(string name, Texture2D texture, bool repeat)
        {
            string path = $"{Dir}/Textures/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.alphaIsTransparency = false;
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- Helpers

        private static Material GetMaterial(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException($"Không tìm thấy shader '{shaderName}'.");

            string path = $"{Dir}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            // Luôn đưa về giá trị mặc định của shader để Rebuild cho kết quả như nhau.
            material.shader = shader;
            var defaults = new Material(shader);
            material.CopyPropertiesFromMaterial(defaults);
            Object.DestroyImmediate(defaults);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static MeshFilter MeshLayer(Transform parent, string name, Material material)
        {
            Transform child = Child(parent, name);
            if (!child.TryGetComponent(out MeshFilter filter)) filter = child.gameObject.AddComponent<MeshFilter>();
            if (!child.TryGetComponent(out MeshRenderer renderer)) renderer = child.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            DisableLighting(renderer);
            return filter;
        }

        private static void DisableLighting(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }
    }
}
