using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.VFXs.Editor
{
    /// <summary>
    /// Tóc lửa dạng lọn khối: các lọn mọc từ chân tóc theo vòng quanh đầu như một mái tóc thật.
    /// Mesh sinh từ bề mặt tóc (EM_Hair_All); chuyển động nằm trong shader FireLocks.
    /// </summary>
    public static class FireHeadLocksBuilder
    {
        private const string Dir = "Assets/_Project/02_Art/3D/MainCharacters/Fire/VFX";
        private const string PrefabPath = Dir + "/Prefabs/FireHead_Locks_VFX.prefab";

        private const string HeroPrefabPath = "Assets/_Project/02_Prefabs/Hero/Hero_Fire_000.prefab";
        private const string HeadBone = "Head";
        private const string VfxName = "FireHead_VFX";

        private const int Segments = 22;
        private const int Sides = 12;

        [MenuItem("Tools/VFX/Rebuild FireHead (Locks)")]
        public static void Build()
        {
            var hairline = new Hairline();
            Mesh shellMesh = hairline.BuildShell();
            Mesh locksMesh = BuildLocksMesh(hairline);
            Material locksMaterial = LoadOrCreate("M_FireHead_Locks", "FireLocks");
            Material shellMaterial = ShellMaterial();
            Material lickMaterial = ParticleMaterial("M_FireHead_Lick", BuildLickTexture(), 1.1f, -0.10f, 0.2f, 0.12f, 0f);
            Material sparkMaterial = ParticleMaterial("M_FireHead_Spark", BuildSparkTexture(), 1.7f, 0.2f, 0.3f, 0.35f, 0.1f);

            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject(VfxName);
            try
            {
                Renderer shell = MeshChild(root.transform, "Hair_Shell", shellMesh, shellMaterial);
                Renderer locks = MeshChild(root.transform, "Fire_Locks", locksMesh, locksMaterial);
                var layers = new[]
                {
                    Licks(root.transform, lickMaterial),
                    Sparks(root.transform, sparkMaterial)
                };

                if (!root.TryGetComponent(out FireHeadVFX controller)) controller = root.AddComponent<FireHeadVFX>();
                controller.SetLayers(layers, shell, locks);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/VFX/Attach FireHead (Locks) To Hero Prefab")]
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

        /// <summary>Gắn vào Head Bone và thay thế VFX lửa đầu đang có.</summary>
        public static GameObject Attach(Transform characterRoot)
        {
            Transform head = null;
            foreach (Transform t in characterRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == HeadBone) head = t;
            }
            if (head == null) throw new MissingReferenceException($"Không tìm thấy xương '{HeadBone}' trong {characterRoot.name}.");

            foreach (FireHeadVFX old in head.GetComponentsInChildren<FireHeadVFX>(true)) Object.DestroyImmediate(old.gameObject);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), head);
            instance.name = VfxName;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            // Bù scale 100 của armature.
            instance.transform.localScale = Vector3.one * (characterRoot.lossyScale.y / head.lossyScale.y);
            return instance;
        }

        // ---------------------------------------------------------------- Lọn lửa

        private struct LockShape
        {
            public Vector3 root, normal;
            /// <summary>Hướng mọc men theo da (chỉ dùng cho chân tóc); zero = tự suy từ pháp tuyến.</summary>
            public Vector3 grow;
            public float length, radius, flare, curl, phase, bendStart;
        }

        private static Mesh BuildLocksMesh(Hairline hairline)
        {
            Mesh hair = AssetDatabase.LoadAssetAtPath<Mesh>(Dir + "/Meshes/EM_Hair_All.asset");
            var surface = new HairSurface(hair);
            var random = new System.Random(5);
            float Rand(float a, float b) => a + (float)random.NextDouble() * (b - a);

            var locks = new List<LockShape>();

            // Vòng chân tóc: chân nhọn cắm vào da, chia đều theo chiều dài đường chân tóc.
            const int count = 18;
            for (int i = 0; i < count; i++)
            {
                hairline.At((i + 0.5f) / count, out Vector3 p, out Vector3 n, out Vector3 outward, out float loose);
                float azimuth = Mathf.Abs(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg);
                float back = Mathf.InverseLerp(95f, 150f, azimuth);
                float ear = 1f - Mathf.Clamp01(Mathf.Abs(azimuth - 88f) / 30f);

                Vector3 grow = Vector3.ProjectOnPlane(Vector3.up * 0.7f - outward, n).normalized;
                Vector3 root = p + outward * Mathf.Lerp(0.046f, 0.022f, ear);
                hairline.Skin(ref root, n);
                locks.Add(new LockShape
                {
                    root = root - n * (0.002f + 0.012f * loose), normal = n, grow = grow,
                    length = Mathf.Lerp(0.34f, 0.31f, back) * Rand(0.92f, 1.12f) * Mathf.Lerp(1f, 0.82f, ear),
                    radius = Mathf.Lerp(0.068f, 0.072f, back) * Rand(0.95f, 1.08f) * Mathf.Lerp(1f, 0.72f, ear),
                    flare = 0.6f, curl = 0.42f * Sign(i), phase = Rand(0f, 6.28f), bendStart = 0.28f
                });
            }

            Ring(locks, surface, 7, 0.24f, 95f, 265f, 0.32f, 0.082f, 0.75f, Rand);   // sau đầu, sát gáy
            Ring(locks, surface, 10, 0.48f, 0f, 360f, 0.37f, 0.086f, 0.60f, Rand);
            Ring(locks, surface, 6, 0.80f, 0f, 360f, 0.33f, 0.092f, 0.55f, Rand);

            // Đỉnh đầu: các lọn cao dần, một ngọn chính uốn cong ở giữa.
            Vector3 top = surface.Top;
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f + 80f) * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                locks.Add(new LockShape
                {
                    root = top + outward * 0.065f - Vector3.up * 0.035f, normal = (outward * 0.7f + Vector3.up).normalized,
                    length = Rand(0.34f, 0.39f), radius = 0.092f, flare = 0.35f, curl = 0.5f * Sign(i), phase = Rand(0f, 6.28f), bendStart = 0.1f
                });
            }
            locks.Add(new LockShape
            {
                root = top - Vector3.up * 0.05f + Vector3.right * 0.03f, normal = new Vector3(0f, 1f, -0.3f).normalized,
                length = 0.68f, radius = 0.125f, flare = 0.1f, curl = 0.62f, phase = 2.6f, bendStart = 0f
            });

            return Weave(locks);
        }

        private static float Sign(int i) => i % 2 == 0 ? 1f : -1f;

        private static void Ring(List<LockShape> locks, HairSurface surface, int count, float height, float from, float to, float length, float radius, float flare, System.Func<float, float, float> rand)
        {
            for (int i = 0; i < count; i++)
            {
                float azimuth = Mathf.Lerp(from, to, (i + 0.5f) / count) + rand(-5f, 5f) + (to - from >= 360f ? height * 40f : 0f);
                surface.Sample(azimuth, height + rand(-0.04f, 0.04f), out Vector3 p, out Vector3 n);
                locks.Add(new LockShape
                {
                    root = p - n * 0.008f, normal = n, length = length * rand(0.88f, 1.15f), radius = radius * rand(0.92f, 1.1f),
                    flare = flare, curl = rand(0.38f, 0.58f) * Sign(i), phase = rand(0f, 6.28f), bendStart = 0.2f
                });
            }
        }

        private static Mesh Weave(List<LockShape> locks)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uv = new List<Vector2>();
            var roots = new List<Vector3>();
            var seeds = new List<Vector2>();
            var triangles = new List<int>();

            for (int l = 0; l < locks.Count; l++)
            {
                LockShape s = locks[l];
                bool hug = s.grow != Vector3.zero;
                Vector3 side = Vector3.Cross(hug ? s.grow : Vector3.up, s.normal);
                side = side.sqrMagnitude < 0.05f ? Vector3.right : side.normalized;
                Vector3 alongSurface = Vector3.Cross(s.normal, side).normalized;
                Vector3 start = (alongSurface + s.normal * s.flare).normalized;
                // Gần đỉnh đầu, hướng dọc mặt tóc nằm ngang nên lọn phải mọc theo pháp tuyến.
                start = Vector3.Slerp(start, s.normal, Mathf.InverseLerp(0.6f, 0.9f, s.normal.y));
                if (hug) start = (s.grow + s.normal * s.flare).normalized;
                Vector3 outward = new Vector3(s.normal.x, 0f, s.normal.z);
                Vector3 end = (Vector3.up + outward * (s.flare * 0.12f)).normalized;

                // Tích phân đường tim của lọn.
                var path = new Vector3[Segments + 1];
                var seedRandom = (l * 0.618f) % 1f;
                path[0] = s.root;
                for (int i = 1; i <= Segments; i++)
                {
                    float t = (float)i / Segments;
                    Vector3 direction = Vector3.Slerp(start, end, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.bendStart, 0.85f, t)));
                    // Chân lọn bám da rồi trườn lên trên mép vỏ; bụng lọn vẫn chìm trong da nên không hở khe.
                    if (hug) direction = Vector3.Slerp((s.grow + s.normal * 0.42f).normalized, direction, Mathf.SmoothStep(0f, 1f, t / 0.3f));
                    direction += side * (s.curl * Mathf.Sin(t * 4.9f + (s.curl > 0f ? 0.3f : 0.1f)) * (0.35f + 1.1f * t));
                    path[i] = path[i - 1] + direction.normalized * (s.length / Segments);
                }

                int first = vertices.Count;
                for (int i = 0; i <= Segments; i++)
                {
                    float t = (float)i / Segments;
                    Vector3 forward = (path[Mathf.Min(i + 1, Segments)] - path[Mathf.Max(i - 1, 0)]).normalized;
                    Vector3 thin = Vector3.Cross(forward, side).normalized;
                    Vector3 wide = Vector3.Cross(thin, forward).normalized;
                    float r = Mathf.Max(0.0004f, s.radius * Profile(t));
                    for (int k = 0; k < Sides; k++)
                    {
                        float a = k * Mathf.PI * 2f / Sides;
                        // Lọn dẹt theo hướng pháp tuyến đầu, nằm ôm như lọn tóc.
                        vertices.Add(path[i] + (wide * Mathf.Cos(a) + thin * (Mathf.Sin(a) * 0.62f)) * r);
                        normals.Add((wide * (Mathf.Cos(a) * 0.62f) + thin * Mathf.Sin(a)).normalized);
                        tangents.Add(new Vector4(side.x, side.y, side.z, 1f));
                        uv.Add(new Vector2((float)k / Sides, t));
                        roots.Add(s.root);
                        seeds.Add(new Vector2(s.phase, seedRandom));
                    }
                }

                for (int i = 0; i < Segments; i++)
                for (int k = 0; k < Sides; k++)
                {
                    int a = first + i * Sides + k;
                    int b = first + i * Sides + (k + 1) % Sides;
                    triangles.Add(a); triangles.Add(b); triangles.Add(a + Sides);
                    triangles.Add(b); triangles.Add(b + Sides); triangles.Add(a + Sides);
                }
            }

            FixWinding(vertices, normals, triangles);

            Mesh mesh = MeshAsset("SM_FireHair_Locks");
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, roots);
            mesh.SetUVs(2, seeds);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            // Shader kéo lọn ra ngoài mesh gốc (co giãn, gió, FireIntensity = 2) nên nới bounds để không bị cull nhầm.
            Bounds bounds = mesh.bounds;
            bounds.Expand(0.9f);
            mesh.bounds = bounds;
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Mesh MeshAsset(string name)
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
            return mesh;
        }

        /// <summary>Hai đầu nhọn, phình ở ~1/3 dưới, đuôi thon dài.</summary>
        private static float Profile(float t)
        {
            const float a = 0.95f, b = 1.55f, peak = a / (a + b);
            return Mathf.Pow(t, a) * Mathf.Pow(1f - t, b) / (Mathf.Pow(peak, a) * Mathf.Pow(1f - peak, b));
        }

        private static void FixWinding(List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
        {
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Vector3 face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                if (Vector3.Dot(face, normals[a] + normals[b] + normals[c]) < 0f)
                {
                    triangles[i + 1] = c;
                    triangles[i + 2] = b;
                }
            }
        }

        /// <summary>Lấy điểm trên mặt tóc theo góc quanh đầu và độ cao tính từ chân tóc (0) tới đỉnh (1).</summary>
        private sealed class HairSurface
        {
            private readonly Vector3[] _vertices;
            private readonly int[] _triangles;
            private readonly Vector3 _center;
            private readonly float _topY;

            public Vector3 Top { get; }

            public HairSurface(Mesh mesh)
            {
                _vertices = mesh.vertices;
                _triangles = mesh.triangles;
                _center = mesh.bounds.center;
                _topY = mesh.bounds.max.y;
                Top = new Vector3(_center.x, _topY, _center.z);
            }

            public void Sample(float azimuth, float height, out Vector3 point, out Vector3 normal)
            {
                Vector3 direction = Quaternion.Euler(0f, azimuth, 0f) * Vector3.forward;
                float bottom = Hairline(azimuth);
                float y = Mathf.Lerp(bottom + 0.012f, _topY - 0.01f, height);
                if (!Raycast(y, direction, out point, out normal))
                {
                    point = new Vector3(_center.x, y, _center.z) + direction * 0.18f;
                    normal = direction;
                }
            }

            private float Hairline(float azimuth)
            {
                Vector3 direction = Quaternion.Euler(0f, azimuth, 0f) * Vector3.forward;
                for (float y = _topY - 0.39f; y < _topY; y += 0.006f)
                {
                    if (Raycast(y, direction, out _, out _)) return y;
                }
                return _center.y;
            }

            private bool Raycast(float y, Vector3 direction, out Vector3 point, out Vector3 normal)
            {
                var origin = new Vector3(_center.x, y, _center.z);
                float best = -1f;
                point = origin;
                normal = direction;
                for (int i = 0; i < _triangles.Length; i += 3)
                {
                    Vector3 a = _vertices[_triangles[i]];
                    Vector3 e1 = _vertices[_triangles[i + 1]] - a, e2 = _vertices[_triangles[i + 2]] - a;
                    Vector3 p = Vector3.Cross(direction, e2);
                    float det = Vector3.Dot(e1, p);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    Vector3 s = origin - a;
                    float u = Vector3.Dot(s, p) / det;
                    if (u < 0f || u > 1f) continue;
                    Vector3 q = Vector3.Cross(s, e1);
                    float w = Vector3.Dot(direction, q) / det;
                    if (w < 0f || u + w > 1f) continue;
                    float distance = Vector3.Dot(e2, q) / det;
                    if (distance <= best) continue;
                    best = distance;
                    point = origin + direction * distance;
                    normal = Vector3.Cross(e1, e2).normalized;
                    if (Vector3.Dot(normal, direction) < 0f) normal = -normal;
                }
                return best > 0f;
            }
        }

        // ---------------------------------------------------------------- Particle

        private static FireHeadVFX.Layer Licks(Transform parent, Material material)
        {
            const float rate = 3.2f;
            ParticleSystem ps = System(parent, "Flame_Licks", "EM_Hair_Crown", material, 10, 2);
            var main = ps.main;
            main.startLifetime = Range(0.7f, 1.1f);
            main.startSize3D = true;
            main.startSizeX = Range(0.09f, 0.14f);
            main.startSizeY = Range(0.13f, 0.22f);
            main.startSizeZ = 1f;
            main.startRotation = Range(-25f * Mathf.Deg2Rad, 25f * Mathf.Deg2Rad);

            var shape = ps.shape;
            // Mảnh lửa bứt ra từ ngọn các lọn, không phải từ da đầu.
            shape.position = new Vector3(0f, 0.17f, 0f);
            shape.scale = new Vector3(1.7f, 1f, 1.7f);

            var emission = ps.emission;
            emission.rateOverTime = rate;
            Rise(ps, 0.22f, 0.42f);
            Fade(ps, 0.2f, 0.55f);
            SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.45f)));
            Sheet(ps, 2, 1);
            return new FireHeadVFX.Layer { system = ps, baseRate = rate, sizeResponse = 0.5f, dragResponse = 1f };
        }

        private static FireHeadVFX.Layer Sparks(Transform parent, Material material)
        {
            const float rate = 9f;
            ParticleSystem ps = System(parent, "Sparks", "EM_Hair_All", material, 20, 3);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = Range(0.8f, 1.6f);
            main.startSize = Range(0.018f, 0.05f);
            main.startSpeed = Range(0.10f, 0.28f);

            var shape = ps.shape;
            shape.position = new Vector3(0f, 0.08f, 0f);
            shape.scale = new Vector3(1.25f, 1.1f, 1.25f);

            var emission = ps.emission;
            emission.rateOverTime = rate;
            Rise(ps, 0.25f, 0.55f);
            Fade(ps, 0.12f, 0.6f);
            SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.2f, 1f), new Keyframe(0.5f, 0.75f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0.1f)));
            Sheet(ps, 2, 1);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.2f;
            noise.frequency = 1.4f;
            return new FireHeadVFX.Layer { system = ps, baseRate = rate, sizeResponse = 0f, dragResponse = 0f };
        }

        private static ParticleSystem System(Transform parent, string name, string emitter, Material material, int max, int order)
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
            main.startSpeed = 0f;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Mesh;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            shape.mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{Dir}/Meshes/{emitter}.asset");

            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.maxParticleSize = 5f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.AgePercent
            });
            return ps;
        }

        private static void Rise(ParticleSystem ps, float min, float max)
        {
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = Range(0f, 0f);
            velocity.y = Range(min, max);
            velocity.z = Range(0f, 0f);
        }

        private static void Fade(ParticleSystem ps, float fadeIn, float fadeOut)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(1f, fadeOut), new GradientAlphaKey(0f, 1f) });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }

        private static void SizeCurve(ParticleSystem ps, AnimationCurve curve)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            size.x = new ParticleSystem.MinMaxCurve(1f, curve);
            size.y = new ParticleSystem.MinMaxCurve(1f, curve);
            size.z = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        /// <summary>Mỗi hạt giữ cố định một hình ngẫu nhiên trong sheet.</summary>
        private static void Sheet(ParticleSystem ps, int columns, int rows)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = columns;
            sheet.numTilesY = rows;
            sheet.frameOverTime = 0f;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        }

        private static ParticleSystem.MinMaxCurve Range(float min, float max) => new ParticleSystem.MinMaxCurve(min, max);

        // ---------------------------------------------------------------- Assets

        private static Renderer MeshChild(Transform parent, string name, Mesh mesh, Material material)
        {
            Transform child = parent.Find(name);
            if (child == null)
            {
                child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                child.SetParent(parent, false);
            }
            child.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return renderer;
        }

        private static Material LoadOrCreate(string name, string shaderFile)
        {
            string path = $"{Dir}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>($"{Dir}/Shaders/{shaderFile}.shader"));
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        /// <summary>Vỏ nền dưới các lọn: gần như một màu cam phẳng để khe giữa các lọn không lộ tóc.</summary>
        private static Material ShellMaterial()
        {
            Material material = LoadOrCreate("M_FireHead_LocksShell", "FireShell");
            material.SetTexture("_NoiseA", BuildNoiseTexture("T_FireHead_Noise_Cells", CellNoise));
            material.SetTexture("_NoiseB", BuildNoiseTexture("T_FireHead_Noise_Flow", FlowNoise));
            material.SetColor("_HotColor", new Color(1f, 0.46f, 0.07f));
            material.SetColor("_MidColor", new Color(1f, 0.30f, 0.035f));
            material.SetColor("_DeepColor", new Color(0.95f, 0.17f, 0.018f));
            material.SetFloat("_Brightness", 1f);
            material.SetFloat("_Speed", 0.4f);
            material.SetFloat("_Displace", 0.006f);
            material.SetFloat("_DepthBias", 0.04f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material ParticleMaterial(string name, Texture2D texture, float brightness, float heat, float cooling, float softness, float additive)
        {
            Material material = LoadOrCreate(name, "StylizedFlame");
            material.SetTexture("_MainTex", texture);
            material.SetFloat("_Brightness", brightness);
            material.SetFloat("_HeatBias", heat);
            material.SetFloat("_AgeCooling", cooling);
            material.SetFloat("_EdgeSoftness", softness);
            material.SetFloat("_Additive", additive);
            material.SetFloat("_BaseFade", 0.01f);
            material.SetFloat("_DepthPull", 0f);
            // Đục hẳn: nền trời sáng lọt qua sẽ làm lửa ngả hồng.
            material.SetFloat("_Opacity", 1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Mảnh lửa lưỡi liềm, hai chiều cong. R = độ dày, G = chiều cao (theo shader StylizedFlame).</summary>
        private static Texture2D BuildLickTexture()
        {
            const int cell = 128;
            var pixels = new Color32[cell * 2 * cell];
            for (int c = 0; c < 2; c++)
            for (int y = 0; y < cell; y++)
            for (int x = 0; x < cell; x++)
            {
                float u = (x + 0.5f) / cell * 2f - 1f;
                float v = (y + 0.5f) / cell;
                if (c == 1) u = -u;
                float t = Mathf.InverseLerp(0.05f, 0.95f, v);
                float center = 0.45f * Mathf.Sin(t * Mathf.PI) - 0.28f;
                float w = 0.46f * Mathf.Pow(Mathf.Sin(t * Mathf.PI), 1.2f);
                float value = w < 0.001f ? 0f : 1f - Mathf.Abs(u - center) / w;
                pixels[y * cell * 2 + c * cell + x] = new Color32((byte)(Mathf.Clamp01(value) * 255f), (byte)(Mathf.Lerp(0.06f, 1f, v) * 255f), 0, 255);
            }
            return SaveTexture("T_FireHead_Lick_2x1", cell * 2, cell, pixels);
        }

        /// <summary>Ô trái: đốm tròn; ô phải: sao bốn cánh.</summary>
        private static Texture2D BuildSparkTexture()
        {
            const int cell = 64;
            var pixels = new Color32[cell * 2 * cell];
            for (int c = 0; c < 2; c++)
            for (int y = 0; y < cell; y++)
            for (int x = 0; x < cell; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / cell * 2f - 1f);
                float v = Mathf.Abs((y + 0.5f) / cell * 2f - 1f);
                float value = c == 0
                    ? 1f - Mathf.Sqrt(u * u + v * v) / 0.62f
                    : 1f - Mathf.Pow(Mathf.Sqrt(u) + Mathf.Sqrt(v), 2f) / 0.95f;
                pixels[y * cell * 2 + c * cell + x] = new Color32((byte)(Mathf.Clamp01(value) * 255f), 64, 0, 255);
            }
            return SaveTexture("T_FireHead_Spark_2x1", cell * 2, cell, pixels);
        }

        private static Texture2D BuildNoiseTexture(string name, System.Func<float, float, float> noise)
        {
            const int size = 128;
            var values = new float[size * size];
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = noise((i % size + 0.5f) / size, (i / size + 0.5f) / size);
                min = Mathf.Min(min, values[i]);
                max = Mathf.Max(max, values[i]);
            }
            var pixels = new Color32[values.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = (byte)(Mathf.InverseLerp(min, max, values[i]) * 255f);
                pixels[i] = new Color32(value, value, value, 255);
            }
            return SaveTexture(name, size, size, pixels, TextureWrapMode.Repeat);
        }

        /// <summary>Noise dạng ô, lặp liền mạch.</summary>
        private static float CellNoise(float u, float v)
        {
            const int cells = 5;
            float x = u * cells, y = v * cells, nearest = 1f;
            for (int cy = Mathf.FloorToInt(y) - 1; cy <= Mathf.FloorToInt(y) + 1; cy++)
            for (int cx = Mathf.FloorToInt(x) - 1; cx <= Mathf.FloorToInt(x) + 1; cx++)
            {
                float dx = cx + Hash(cx, cy, cells, 1) - x, dy = cy + Hash(cx, cy, cells, 2) - y;
                nearest = Mathf.Min(nearest, Mathf.Sqrt(dx * dx + dy * dy));
            }
            return 1f - nearest;
        }

        /// <summary>Noise mềm nhiều tầng, lặp liền mạch.</summary>
        private static float FlowNoise(float u, float v)
        {
            float sum = 0f, weight = 0.5f;
            for (int cells = 4; cells <= 16; cells *= 2, weight *= 0.5f)
            {
                float x = u * cells, y = v * cells;
                int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
                float fx = Mathf.SmoothStep(0f, 1f, x - x0), fy = Mathf.SmoothStep(0f, 1f, y - y0);
                sum += weight * Mathf.Lerp(
                    Mathf.Lerp(Hash(x0, y0, cells, 3), Hash(x0 + 1, y0, cells, 3), fx),
                    Mathf.Lerp(Hash(x0, y0 + 1, cells, 3), Hash(x0 + 1, y0 + 1, cells, 3), fx), fy);
            }
            return sum;
        }

        private static float Hash(int x, int y, int period, int seed)
        {
            x = (x % period + period) % period;
            y = (y % period + period) % period;
            return Mathf.Repeat(Mathf.Sin(x * 127.1f + y * 311.7f + seed * 74.7f) * 4375.85f, 1f);
        }

        private static Texture2D SaveTexture(string name, int width, int height, Color32[] pixels, TextureWrapMode wrap = TextureWrapMode.Clamp)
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
            importer.wrapMode = wrap;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
