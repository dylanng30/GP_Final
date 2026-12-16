using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.VFXs.Editor
{
    /// <summary>
    /// Sinh texture, emitter mesh, material và prefab FireHead_VFX từ chính mesh tóc của nhân vật.
    /// Chạy lại từ menu Tools/VFX sẽ ghi đè các asset sinh ra (giữ nguyên GUID).
    /// </summary>
    public static class FireHeadVFXBuilder
    {
        private const string FireDir = "Assets/_Project/02_Art/3D/MainCharacters/Fire";
        private const string Dir = FireDir + "/VFX";
        private const string ModelPath = FireDir + "/2711_Fire_rig_anim.fbx";
        private const string PrefabPath = Dir + "/Prefabs/FireHead_VFX.prefab";
        private const string HeroPrefabPath = "Assets/_Project/02_Prefabs/Hero/Hero_Fire_000.prefab";
        private const string HairName = "CHIBI_Retopo_Hair";
        private const string HeadBone = "Head";
        private const string VfxName = "FireHead_VFX";

        private const int Columns = 8;   // khung hình trong một chu kỳ
        private const int Rows = 4;      // biến thể hình dáng
        private const int Cell = 256;
        private const int CoveragePoints = 66;

        [MenuItem("Tools/VFX/Rebuild FireHead VFX")]
        public static void Build()
        {
            foreach (string folder in new[] { "Textures", "Materials", "Meshes", "Prefabs" })
            {
                if (!AssetDatabase.IsValidFolder($"{Dir}/{folder}")) AssetDatabase.CreateFolder(Dir, folder);
            }

            Texture2D flame = BuildFlameTexture();
            Texture2D ember = BuildEmberTexture();
            BuildEmitterMeshes(out Mesh crown, out Mesh top, out Mesh sides, out Mesh back, out Mesh all, out Mesh coverage);

            Material body = FlameMaterial("M_FireHead_Flame", flame, 1.1f, -0.02f, 0.35f, 0.10f, 0.97f, 0.05f, 0.07f);
            Material core = FlameMaterial("M_FireHead_Core", flame, 1.15f, 0.22f, 0.30f, 0.25f, 0.92f, 0.10f, 0.045f);
            Material spark = FlameMaterial("M_FireHead_Ember", ember, 2.2f, 0.25f, 0.45f, 0.5f, 1f, 0.8f, 0f);

            // Sửa prefab tại chỗ: tạo lại từ đầu sẽ đổi fileID và làm đứt liên kết của các instance đã gắn.
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject(VfxName);
            try
            {
                var layers = new List<FireHeadVFX.Layer>
                {
                    // Lớp lõi vàng phủ kín toàn bộ mặt tóc, nằm dưới các ngọn lửa lớn.
                    Flame(root.transform, "Main_Core", coverage, core, new FlameSettings
                    {
                        evenCoverage = true, rate = 100f, max = 110, order = 0, tilt = 14f, noise = 0.05f,
                        life = new Vector2(0.55f, 0.90f), width = new Vector2(0.16f, 0.24f), height = new Vector2(0.16f, 0.25f),
                        outward = new Vector2(0.01f, 0.04f), rise = new Vector2(0.04f, 0.12f)
                    }),
                    // A. Lửa chính: viền trán và đỉnh đầu, thêm cụm ngọn cao ở giữa tạo hình chóp lửa.
                    Flame(root.transform, "Main_Fire", top, body, new FlameSettings
                    {
                        rate = 42f, max = 60, order = 1, tilt = 16f, noise = 0.09f,
                        life = new Vector2(0.65f, 1.0f), width = new Vector2(0.26f, 0.38f), height = new Vector2(0.24f, 0.38f),
                        outward = new Vector2(0.02f, 0.08f), rise = new Vector2(0.08f, 0.20f)
                    }),
                    Flame(root.transform, "Main_Crown", crown, body, new FlameSettings
                    {
                        rate = 13f, max = 20, order = 1, tilt = 12f, noise = 0.10f,
                        life = new Vector2(0.80f, 1.15f), width = new Vector2(0.36f, 0.50f), height = new Vector2(0.38f, 0.54f),
                        outward = new Vector2(0.00f, 0.05f), rise = new Vector2(0.08f, 0.18f)
                    }),
                    // B. Lửa hai bên: ôm thái dương và phần tóc trên/sau tai.
                    Flame(root.transform, "Side_Fire", sides, body, new FlameSettings
                    {
                        rate = 40f, max = 50, order = 1, tilt = 18f, noise = 0.08f,
                        life = new Vector2(0.60f, 0.90f), width = new Vector2(0.17f, 0.25f), height = new Vector2(0.20f, 0.32f),
                        outward = new Vector2(0.04f, 0.12f), rise = new Vector2(0.08f, 0.20f)
                    }),
                    // C. Lửa phía sau: sau đầu xuống tới gáy.
                    Flame(root.transform, "Back_Fire", back, body, new FlameSettings
                    {
                        rate = 34f, max = 45, order = 1, tilt = 18f, noise = 0.08f,
                        life = new Vector2(0.65f, 0.95f), width = new Vector2(0.24f, 0.34f), height = new Vector2(0.22f, 0.36f),
                        outward = new Vector2(0.04f, 0.12f), rise = new Vector2(0.08f, 0.20f)
                    }),
                    // D. Tàn lửa.
                    Embers(root.transform, all, spark)
                };

                if (!root.TryGetComponent(out FireHeadVFX controller)) controller = root.AddComponent<FireHeadVFX>();
                controller.SetLayers(layers.ToArray());
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/VFX/Attach FireHead VFX To Hero Prefab")]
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

        /// <summary>Gắn VFX vào Head Bone; nếu đã có thì giữ nguyên instance cũ.</summary>
        public static GameObject Attach(Transform characterRoot)
        {
            Transform head = FindDeep(characterRoot, HeadBone);
            if (head == null) throw new MissingReferenceException($"Không tìm thấy xương '{HeadBone}' trong {characterRoot.name}.");

            Transform existing = head.Find(VfxName);
            if (existing != null) return existing.gameObject;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, head);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            // Rig xuất từ Blender có scale 100 ở armature; bù lại để 1 đơn vị của VFX = 1 đơn vị của nhân vật.
            float boneScale = head.lossyScale.y / characterRoot.lossyScale.y;
            instance.transform.localScale = Vector3.one / boneScale;
            return instance;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        // ---------------------------------------------------------------- Particle systems

        private struct FlameSettings
        {
            public bool evenCoverage;
            public float rate, tilt, noise;
            public int max, order;
            public Vector2 life, width, height, outward, rise;
        }

        private static FireHeadVFX.Layer Flame(Transform parent, string name, Mesh emitter, Material material, FlameSettings s)
        {
            ParticleSystem ps = CreateSystem(parent, name, emitter, s.max);

            var main = ps.main;
            main.startLifetime = Range(s.life);
            main.startSpeed = Range(s.outward);
            main.startSize3D = true;
            main.startSizeX = Range(s.width);
            main.startSizeY = Range(s.height);
            main.startSizeZ = 1f;
            main.startRotation = Range(new Vector2(-s.tilt, s.tilt) * Mathf.Deg2Rad);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 0.88f, 0.82f));

            var emission = ps.emission;
            emission.rateOverTime = s.rate;

            if (s.evenCoverage)
            {
                main.duration = CoveragePoints / s.rate;
                var shape = ps.shape;
                shape.meshShapeType = ParticleSystemMeshShapeType.Vertex;
                shape.meshSpawnMode = ParticleSystemShapeMultiModeValue.Loop;
                shape.meshSpawnSpeed = 1f;
                shape.randomPositionAmount = 0.02f;
            }

            Rise(ps, s.rise);

            // Bùng lên nhanh rồi vươn dài và thon lại: ngọn lửa co giãn thay vì phóng to đều.
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            size.x = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.45f, 0.25f, 1f, 0.6f, 0.9f, 1f, 0.45f));
            size.y = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.25f, 0.35f, 0.9f, 0.7f, 1f, 1f, 0.8f));
            size.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));

            // Alpha = phần "thịt" còn lại của ngọn lửa, shader dùng để ăn mòn viền.
            FadeInOut(ps, 0.16f, 0.5f);
            Wobble(ps, s.noise, 1.1f, 0.6f);

            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = Range(new Vector2(-18f, 18f) * Mathf.Deg2Rad);

            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = Columns;
            sheet.numTilesY = Rows;
            sheet.animation = ParticleSystemAnimationType.SingleRow;
            sheet.rowMode = ParticleSystemAnimationRowMode.Random;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            sheet.cycleCount = 1;

            ConfigureRenderer(ps, material, s.order);
            // Gốc lửa nằm ngay điểm phát trên tóc nên lửa luôn mọc lên, không tràn xuống mặt.
            ps.GetComponent<ParticleSystemRenderer>().pivot = new Vector3(0f, 0.31f, 0f);

            return new FireHeadVFX.Layer { system = ps, baseRate = s.rate, sizeResponse = 1f, dragResponse = 1f };
        }

        private static FireHeadVFX.Layer Embers(Transform parent, Mesh emitter, Material material)
        {
            const float rate = 14f;
            ParticleSystem ps = CreateSystem(parent, "Embers", emitter, 30);

            var main = ps.main;
            main.startLifetime = Range(new Vector2(0.6f, 1.3f));
            main.startSpeed = Range(new Vector2(0.08f, 0.28f));
            main.startSize = Range(new Vector2(0.014f, 0.034f));
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 0.7f, 0.5f));
            // Tàn lửa tách khỏi đầu và ở lại phía sau khi nhân vật chạy.
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            Rise(ps, new Vector2(0.35f, 0.75f));
            FadeInOut(ps, 0.08f, 0.55f);
            Wobble(ps, 0.28f, 1.6f, 0.8f);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            AnimationCurve shrink = Curve(0f, 0.6f, 0.15f, 1f, 0.6f, 0.8f, 1f, 0.2f);
            size.x = new ParticleSystem.MinMaxCurve(1f, shrink);
            size.y = new ParticleSystem.MinMaxCurve(1f, shrink);
            size.z = new ParticleSystem.MinMaxCurve(1f, shrink);

            ConfigureRenderer(ps, material, 2);
            return new FireHeadVFX.Layer { system = ps, baseRate = rate, sizeResponse = 0f, dragResponse = 0f };
        }

        private static ParticleSystem CreateSystem(Transform parent, string name, Mesh emitter, int maxParticles)
        {
            Transform child = parent.Find(name);
            if (child == null)
            {
                child = new GameObject(name).transform;
                child.SetParent(parent, false);
            }
            if (!child.TryGetComponent(out ParticleSystem ps)) ps = child.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = maxParticles;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Mesh;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            shape.mesh = emitter;

            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            return ps;
        }

        private static void Rise(ParticleSystem ps, Vector2 speed)
        {
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            // World space: lửa luôn bốc thẳng lên dù đầu đang cúi hay nghiêng.
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = Range(Vector2.zero);
            velocity.y = Range(speed);
            velocity.z = Range(Vector2.zero);
        }

        private static void Wobble(ParticleSystem ps, float strength, float frequency, float scroll)
        {
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = frequency;
            noise.scrollSpeed = scroll;
            noise.damping = true;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Medium;
        }

        private static void FadeInOut(ParticleSystem ps, float fadeInEnd, float fadeOutStart)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeInEnd), new GradientAlphaKey(1f, fadeOutStart), new GradientAlphaKey(0f, 1f) });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }

        private static void ConfigureRenderer(ParticleSystem ps, Material material, int order)
        {
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.sortingOrder = order;
            renderer.maxParticleSize = 5f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.UV2,
                ParticleSystemVertexStream.AnimBlend,
                ParticleSystemVertexStream.AgePercent
            });
        }

        private static ParticleSystem.MinMaxCurve Range(Vector2 v) => new ParticleSystem.MinMaxCurve(v.x, v.y);

        private static AnimationCurve Curve(params float[] timeValue)
        {
            var curve = new AnimationCurve();
            for (int i = 0; i < timeValue.Length; i += 2) curve.AddKey(timeValue[i], timeValue[i + 1]);
            return curve;
        }

        // ---------------------------------------------------------------- Emitter meshes

        /// <summary>
        /// Lấy bề mặt tóc trong không gian Head Bone (đơn vị mét) rồi chia vùng. Các mesh này chỉ dùng làm
        /// vùng phát hạt, không được render; FBX gốc không bị đụng tới.
        /// </summary>
        private static void BuildEmitterMeshes(out Mesh crown, out Mesh top, out Mesh sides, out Mesh back, out Mesh all, out Mesh coverage)
        {
            var character = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
            var baked = new Mesh();
            try
            {
                character.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Transform head = FindDeep(character.transform, HeadBone);
                var hair = FindDeep(character.transform, HairName).GetComponent<SkinnedMeshRenderer>();
                hair.BakeMesh(baked, true);

                Matrix4x4 toHead = Matrix4x4.TRS(head.position, head.rotation, Vector3.one).inverse * hair.transform.localToWorldMatrix;
                Vector3[] v = baked.vertices;
                for (int i = 0; i < v.Length; i++) v[i] = toHead.MultiplyPoint3x4(v[i]);
                int[] tris = baked.triangles;

                var bounds = new Bounds(v[0], Vector3.zero);
                foreach (Vector3 p in v) bounds.Encapsulate(p);

                var crownTris = new List<int>();
                var topTris = new List<int>();
                var sideTris = new List<int>();
                var backTris = new List<int>();
                var allTris = new List<int>();

                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
                    Vector3 center = (a + b + c) / 3f;
                    Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                    Vector3 outward = (center - bounds.center).normalized;
                    // Bỏ mặt trong của mũ tóc.
                    if (Vector3.Dot(normal, outward) < 0f) continue;

                    float height = Mathf.InverseLerp(bounds.min.y, bounds.max.y, center.y);
                    Add(allTris, tris, i);
                    if (height > 0.86f) Add(crownTris, tris, i);
                    if (height > 0.5f) Add(topTris, tris, i);
                    // Viền trán hẹp nên dễ hở: tăng trọng số phát hạt bằng cách lặp tam giác.
                    if (outward.z > 0.45f && height < 0.8f)
                    {
                        Add(allTris, tris, i);
                        Add(topTris, tris, i);
                        Add(topTris, tris, i);
                    }
                    // Dải tóc ngay trên tai cũng hẹp, cần dày hơn.
                    if (Mathf.Abs(outward.x) > 0.7f && height > 0.3f && height < 0.75f) Add(allTris, tris, i);
                    // Tóc mai trước tai chỉ dùng lớp lõi nhỏ; ngọn lớn ở đây sẽ che mặt và tai.
                    bool nearFace = outward.z > -0.1f && height < 0.38f;
                    if (Mathf.Abs(outward.x) > 0.55f && height < 0.85f && !nearFace) Add(sideTris, tris, i);
                    if (outward.z < -0.35f && height < 0.85f) Add(backTris, tris, i);
                }

                crown = SaveEmitter("EM_Hair_Crown", v, crownTris);
                top = SaveEmitter("EM_Hair_Top", v, topTris);
                sides = SaveEmitter("EM_Hair_Sides", v, sideTris);
                back = SaveEmitter("EM_Hair_Back", v, backTris);
                all = SaveEmitter("EM_Hair_All", v, allTris);
                coverage = SaveCoveragePoints("EM_Hair_Coverage", v, allTris);
            }
            finally
            {
                Object.DestroyImmediate(character);
                Object.DestroyImmediate(baked);
            }
        }

        /// <summary>
        /// Điểm phát rải đều khắp mặt tóc (farthest-point sampling). Phát ngẫu nhiên luôn có lúc hở một mảng;
        /// quét lần lượt qua các điểm này thì mọi vùng đều có lửa.
        /// </summary>
        private static Mesh SaveCoveragePoints(string name, Vector3[] v, List<int> tris)
        {
            var candidates = new List<Vector3>();
            var normals = new List<Vector3>();
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
                candidates.Add((a + b + c) / 3f);
                normals.Add(Vector3.Cross(b - a, c - a).normalized);
            }

            var distance = new float[candidates.Count];
            for (int i = 0; i < distance.Length; i++) distance[i] = float.MaxValue;
            var points = new List<Vector3>();
            var pointNormals = new List<Vector3>();
            int next = 0;
            for (int n = 0; n < CoveragePoints; n++)
            {
                points.Add(candidates[next]);
                pointNormals.Add(normals[next]);
                int farthest = 0;
                for (int i = 0; i < candidates.Count; i++)
                {
                    distance[i] = Mathf.Min(distance[i], (candidates[i] - candidates[next]).sqrMagnitude);
                    if (distance[i] > distance[farthest]) farthest = i;
                }
                next = farthest;
            }

            Mesh mesh = LoadOrCreateMesh(name);
            mesh.SetVertices(points);
            mesh.SetNormals(pointNormals);
            var indices = new int[points.Count / 3 * 3];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh LoadOrCreateMesh(string name)
        {
            string path = $"{Dir}/Meshes/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.name = name;
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void Add(List<int> list, int[] tris, int i)
        {
            list.Add(tris[i]);
            list.Add(tris[i + 1]);
            list.Add(tris[i + 2]);
        }

        private static Mesh SaveEmitter(string name, Vector3[] source, List<int> tris)
        {
            var map = new Dictionary<int, int>();
            var vertices = new List<Vector3>();
            var indices = new List<int>(tris.Count);
            foreach (int index in tris)
            {
                if (!map.TryGetValue(index, out int mapped))
                {
                    mapped = vertices.Count;
                    map.Add(index, mapped);
                    vertices.Add(source[index]);
                }
                indices.Add(mapped);
            }

            Mesh mesh = LoadOrCreateMesh(name);
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- Textures & materials

        private static Material FlameMaterial(string name, Texture2D texture, float brightness, float heat, float cooling, float softness, float opacity, float additive, float depthPull)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Dir + "/Shaders/StylizedFlame.shader");
            string path = $"{Dir}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_MainTex", texture);
            material.SetColor("_CoreColor", new Color(1f, 0.60f, 0.07f));
            material.SetColor("_MidColor", new Color(1f, 0.17f, 0.008f));
            material.SetColor("_TipColor", new Color(0.85f, 0.03f, 0.002f));
            material.SetFloat("_Brightness", brightness);
            material.SetFloat("_HeatBias", heat);
            material.SetFloat("_AgeCooling", cooling);
            material.SetFloat("_EdgeSoftness", softness);
            material.SetFloat("_Opacity", opacity);
            material.SetFloat("_Additive", additive);
            material.SetFloat("_DepthPull", depthPull);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D BuildFlameTexture()
        {
            int width = Columns * Cell, height = Rows * Cell;
            var pixels = new Color32[width * height];
            for (int row = 0; row < Rows; row++)
            for (int column = 0; column < Columns; column++)
            for (int y = 0; y < Cell; y++)
            for (int x = 0; x < Cell; x++)
            {
                float u = (x + 0.5f) / Cell * 2f - 1f;
                float v = (y + 0.5f) / Cell;
                float value = FlameField(u, v, (float)column / Columns, row);
                // Hàng 0 của flipbook nằm ở mép trên texture.
                int index = ((Rows - 1 - row) * Cell + y) * width + column * Cell + x;
                pixels[index] = new Color32((byte)(Mathf.Clamp01(value) * 255f), (byte)(v * 255f), 0, 255);
            }
            return SaveTexture("T_FireHead_Flame_8x4", width, height, pixels);
        }

        /// <summary>Trường độ dày của một ngọn lửa hoạt hình: 0 ở viền, 1 ở lõi; lặp kín theo phase.</summary>
        private static float FlameField(float u, float v, float phase, int variant)
        {
            if (v <= 0.04f || v >= 0.97f) return 0f;
            float seed = variant * 1.7f;
            float t = phase * Mathf.PI * 2f;
            float y = Mathf.InverseLerp(0.04f, 0.97f, v);

            float main = Tongue(u, y, t, seed, 0f, 0.62f, 1f, 0.30f);
            // Hai lưỡi phụ thấp hơn tạo silhouette chẻ ngọn.
            float side = variant % 2 == 0 ? 1f : -1f;
            float left = Tongue(u, y, t, seed + 2.1f, -0.44f * side, 0.34f, 0.66f + 0.07f * Mathf.Sin(t + seed), 0.16f);
            float right = Tongue(u, y, t, seed + 4.3f, 0.48f * side, 0.28f, 0.50f + 0.08f * Mathf.Sin(t + seed + 2f), 0.13f);
            return SmoothMax(main, SmoothMax(left, right, 0.12f), 0.12f);
        }

        private static float Tongue(float u, float y, float t, float seed, float offset, float halfWidth, float top, float sway)
        {
            float h = y / top;
            if (h >= 1f) return -1f;
            // Sóng chạy từ gốc lên ngọn nên lửa uốn lượn lên trên.
            float bend = sway * h * Mathf.Sin(h * 4.2f - t + seed);
            // Các lưỡi chung một gốc rồi mới tỏa ra.
            float center = offset * Mathf.Pow(y, 0.6f) + bend;
            float profile = Mathf.Pow(h, 0.5f) * Mathf.Pow(1f - h, 0.95f) * 2.0f;
            float ripple = 1f + 0.16f * Mathf.Sin(h * 9f - t * 2f + seed * 2.3f);
            float w = halfWidth * profile * ripple;
            return w < 0.0001f ? -1f : Mathf.Max(-1f, 1f - Mathf.Abs(u - center) / w);
        }

        private static float SmoothMax(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (a - b) / k);
            return Mathf.Lerp(b, a, h) + k * h * (1f - h);
        }

        private static Texture2D BuildEmberTexture()
        {
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                float v = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                // Hình thoi bo tròn, đọc ra "tàn lửa" chứ không phải chấm tròn.
                float value = 1f - Mathf.Pow(Mathf.Pow(u * 1.25f, 1.3f) + Mathf.Pow(v, 1.3f), 1f / 1.3f) * 1.05f;
                pixels[y * size + x] = new Color32((byte)(Mathf.Clamp01(value) * 255f), 80, 0, 255);
            }
            return SaveTexture("T_FireHead_Ember", size, size, pixels);
        }

        private static Texture2D SaveTexture(string name, int width, int height, Color32[] pixels)
        {
            string path = $"{Dir}/Textures/{name}.png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
