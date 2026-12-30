using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Game.Editor.Environment
{
    /// <summary>
    /// Tính trên GPU tỉ lệ nhìn thấy nguồn sáng của một loạt điểm: với mỗi hướng, vẽ bản đồ khoảng cách của các vật chắn
    /// rồi so với khoảng cách của từng điểm. Dùng cho cả bóng nắng trên đất lẫn bóng tối ở các góc khuất của nhà.
    /// </summary>
    internal sealed class ShadeBaker : IDisposable
    {
        internal struct Caster
        {
            public Mesh mesh;
            public int submesh;
            public Matrix4x4 matrix;

            [Tooltip("Texture có alpha để khoét lá. Null nếu là vật đặc")]
            public Texture clipMap;
        }

        private const int DepthPass = 0;
        private const int SurfacePass = 1;
        private const int AccumulatePass = 2;

        private readonly Material _material;
        private readonly CommandBuffer _commands = new CommandBuffer { name = "ShadeBake" };

        public ShadeBaker()
        {
            Shader shader = Shader.Find("Hidden/Game/ShadeBake");
            if (shader == null) throw new InvalidOperationException("Không tìm thấy shader Hidden/Game/ShadeBake.");
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        public void Dispose()
        {
            _commands.Release();
            Object.DestroyImmediate(_material);
        }

        /// <summary>Các hướng rải đều trên nửa bầu trời phía trên.</summary>
        public static Vector3[] SkyDirections(int count)
        {
            var directions = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float y = Mathf.Lerp(0.97f, 0.08f, (i + 0.5f) / count);
                float angle = i * 2.39996f;
                float radius = Mathf.Sqrt(1f - y * y);
                directions[i] = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
            }
            return directions;
        }

        /// <summary>Các hướng lệch nhẹ quanh mặt trời, cho mép bóng mềm.</summary>
        public static Vector3[] SunDirections(Vector3 toSun, int count, float spreadDegrees)
        {
            Quaternion rotation = Quaternion.LookRotation(toSun);
            var directions = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = new Vector2(Mathf.Cos(i * 2.39996f), Mathf.Sin(i * 2.39996f)) * (spreadDegrees * Mathf.Sqrt((i + 0.5f) / count));
                directions[i] = rotation * Quaternion.Euler(offset.x, offset.y, 0f) * Vector3.forward;
            }
            return directions;
        }

        /// <summary>Vẽ vị trí và pháp tuyến của mặt trên cùng vào hai texture phủ vùng <paramref name="rect"/> (min x, min z, 1/cỡ, 1/cỡ).</summary>
        public (RenderTexture positions, RenderTexture normals) RenderSurface(IEnumerable<Caster> surfaces, Vector4 rect, int size)
        {
            var results = new RenderTexture[2];
            for (int i = 0; i < 2; i++)
            {
                results[i] = CreateTarget(size, RenderTextureFormat.ARGBFloat, 24);
                _commands.Clear();
                _commands.SetRenderTarget(results[i]);
                _commands.ClearRenderTarget(true, true, Color.clear);
                _commands.SetGlobalVector("_SurfaceRect", rect);
                _commands.SetGlobalFloat("_OutputNormal", i);
                foreach (Caster surface in surfaces) _commands.DrawMesh(surface.mesh, surface.matrix, _material, surface.submesh, SurfacePass);
                Graphics.ExecuteCommandBuffer(_commands);
            }
            return (results[0], results[1]);
        }

        /// <summary>
        /// Trả về tỉ lệ nhìn thấy nguồn sáng 0..1 của từng điểm, theo thứ tự hàng của texture vị trí.
        /// <paramref name="useCosine"/> tính trọng số theo góc tới của bầu trời. Điểm không nhận hướng nào thì lấy <paramref name="fallback"/>.
        /// </summary>
        public float[] Bake(Texture positions, Texture normals, Vector3[] directions, List<Caster> casters, Bounds bounds,
            int mapSize, float bias, float normalOffset, bool useCosine, float fallback)
        {
            RenderTexture depth = CreateTarget(mapSize, RenderTextureFormat.RFloat, 0);
            RenderTexture sum = CreateTarget(positions.width, RenderTextureFormat.RGFloat, 0);
            var clipBlock = new MaterialPropertyBlock();
            var solidBlock = new MaterialPropertyBlock();
            solidBlock.SetFloat("_UseClip", 0f);
            try
            {
                _commands.Clear();
                _commands.SetRenderTarget(sum);
                _commands.ClearRenderTarget(false, true, Color.clear);
                Graphics.ExecuteCommandBuffer(_commands);

                foreach (Vector3 toLight in directions)
                {
                    Quaternion rotation = Quaternion.LookRotation(-toLight, Mathf.Abs(toLight.y) > 0.99f ? Vector3.forward : Vector3.up);
                    _commands.Clear();
                    _commands.SetGlobalVector("_BakeCenter", bounds.center);
                    _commands.SetGlobalVector("_BakeRight", rotation * Vector3.right);
                    _commands.SetGlobalVector("_BakeUp", rotation * Vector3.up);
                    _commands.SetGlobalVector("_BakeForward", -toLight);
                    _commands.SetGlobalFloat("_BakeHalfSize", bounds.extents.magnitude);
                    _commands.SetRenderTarget(depth);
                    _commands.ClearRenderTarget(false, true, new Color(1e6f, 0f, 0f, 0f));
                    foreach (Caster caster in casters)
                    {
                        MaterialPropertyBlock block = solidBlock;
                        if (caster.clipMap != null)
                        {
                            block = clipBlock;
                            block.SetFloat("_UseClip", 1f);
                            block.SetTexture("_ClipMap", caster.clipMap);
                        }
                        _commands.DrawMesh(caster.mesh, caster.matrix, _material, caster.submesh, DepthPass, block);
                    }

                    _commands.SetRenderTarget(sum);
                    _commands.SetGlobalTexture("_DepthMap", depth);
                    _commands.SetGlobalTexture("_PointPositions", positions);
                    _commands.SetGlobalTexture("_PointNormals", normals);
                    _commands.SetGlobalFloat("_DepthBias", bias);
                    _commands.SetGlobalFloat("_NormalOffset", normalOffset);
                    _commands.SetGlobalFloat("_UseCosine", useCosine ? 1f : 0f);
                    _commands.DrawProcedural(Matrix4x4.identity, _material, AccumulatePass, MeshTopology.Triangles, 3);
                    Graphics.ExecuteCommandBuffer(_commands);
                }

                AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(sum);
                request.WaitForCompletion();
                if (request.hasError) throw new InvalidOperationException("Không đọc lại được kết quả bake từ GPU.");

                NativeArray<Vector2> values = request.GetData<Vector2>();
                var result = new float[values.Length];
                float softening = directions.Length * 0.01f;
                for (int i = 0; i < result.Length; i++) result[i] = (values[i].x + softening * fallback) / (values[i].y + softening);
                return result;
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(depth);
                Object.DestroyImmediate(sum);
            }
        }

        private static RenderTexture CreateTarget(int size, RenderTextureFormat format, int depthBits)
        {
            var target = new RenderTexture(size, size, depthBits, format, RenderTextureReadWrite.Linear)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            target.Create();
            return target;
        }
    }
}
