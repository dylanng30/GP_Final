using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.World
{
    /// <summary>
    /// Vẽ toàn bộ cỏ, bụi, hoa bằng GPU instancing thay cho hàng nghìn GameObject có LODGroup.
    /// Ô nằm ngoài khung nhìn hoặc quá xa bị bỏ qua cả ô, sau đó từng cụm tự chọn LOD theo khoảng cách như LODGroup gốc.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class VegetationRenderer : MonoBehaviour
    {
        // Giới hạn của Graphics.RenderMeshInstanced cho một lần gọi.
        private const int MaxInstancesPerCall = 1023;

        [SerializeField] private VegetationData data;

        [Tooltip("Nấc mật độ cho từng mức chất lượng, theo thứ tự trong Project Settings > Quality. 1 = 25%, 2 = 50%, 3 = 75%, 4 = 100%")]
        [SerializeField, Range(1, VegetationData.TierCount)] private int[] tierPerQuality = { 1, 2, 3, 4, 4, 4 };

        [Tooltip("LOD Bias thấp nhất áp dụng cho cỏ. Mức chất lượng thấp đã giảm mật độ, nếu cắt cả tầm nhìn thì gần như mất hết cỏ")]
        [SerializeField, Min(0.1f)] private float minLodBias = 0.7f;

        private readonly Plane[] _planes = new Plane[6];
        private Matrix4x4[][][] _matrices;   // [ô][nhóm][cụm]
        private Matrix4x4[][][] _visible;    // [loại][LOD][cụm]
        private int[][] _visibleCounts;      // [loại][LOD]
        private float[][] _sqrLodDistances;  // [loại][LOD], ở scale 1
        private float[] _maxScales;          // [loại]
        private float _maxDistance;
        private Bounds _visibleBounds;

        public VegetationData Data => data;

        /// <summary>Số cụm và số lần gọi vẽ của lượt vẽ gần nhất, để đo hiệu năng.</summary>
        public int LastInstanceCount { get; private set; }
        public int LastCallCount { get; private set; }

        private void OnEnable()
        {
            Rebuild();
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        /// <summary>Dựng lại bộ đệm từ <see cref="data"/>. Tool gọi hàm này sau khi bake.</summary>
        public void Rebuild()
        {
            _matrices = null;
            if (data == null) return;

            int prototypeCount = data.prototypes.Length;
            var totals = new int[prototypeCount];
            var maxScales = new float[prototypeCount];
            var matrices = new Matrix4x4[data.cells.Length][][];
            for (int c = 0; c < data.cells.Length; c++)
            {
                VegetationData.Batch[] batches = data.cells[c].batches;
                matrices[c] = new Matrix4x4[batches.Length][];
                for (int b = 0; b < batches.Length; b++)
                {
                    VegetationData.Instance[] instances = batches[b].instances;
                    var batchMatrices = new Matrix4x4[instances.Length];
                    for (int i = 0; i < instances.Length; i++)
                    {
                        batchMatrices[i] = Matrix4x4.TRS(instances[i].position, instances[i].rotation, Vector3.one * instances[i].scale);
                        maxScales[batches[b].prototype] = Mathf.Max(maxScales[batches[b].prototype], instances[i].scale);
                    }
                    matrices[c][b] = batchMatrices;
                    totals[batches[b].prototype] += instances.Length;
                }
            }

            _visible = new Matrix4x4[prototypeCount][][];
            _visibleCounts = new int[prototypeCount][];
            _sqrLodDistances = new float[prototypeCount][];
            _maxScales = maxScales;
            for (int p = 0; p < prototypeCount; p++)
            {
                int lodCount = data.prototypes[p].lodMeshes.Length;
                _visible[p] = new Matrix4x4[lodCount][];
                for (int l = 0; l < lodCount; l++) _visible[p][l] = new Matrix4x4[totals[p]];
                _visibleCounts[p] = new int[lodCount];
                _sqrLodDistances[p] = new float[lodCount];
            }
            _matrices = matrices;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (_matrices == null || !IsTargetCamera(camera)) return;

            Collect(camera);
            Draw(camera);
        }

        /// <summary>Khi chơi chỉ vẽ cho camera chính, để camera xem trước hero trong menu không tốn công.</summary>
        private static bool IsTargetCamera(Camera camera)
        {
            if (camera.cameraType == CameraType.SceneView) return true;
            if (camera.cameraType != CameraType.Game) return false;

            return !Application.isPlaying || camera.CompareTag("MainCamera");
        }

        private void Collect(Camera camera)
        {
            UpdateLodDistances(camera);
            foreach (int[] counts in _visibleCounts) Array.Clear(counts, 0, counts.Length);

            GeometryUtility.CalculateFrustumPlanes(camera, _planes);
            Vector3 eye = camera.transform.position;
            float sqrMaxDistance = _maxDistance * _maxDistance;
            int tier = CurrentTier();
            bool hasBounds = false;

            for (int c = 0; c < _matrices.Length; c++)
            {
                ref VegetationData.Cell cell = ref data.cells[c];
                if (cell.bounds.SqrDistance(eye) > sqrMaxDistance) continue;
                if (!GeometryUtility.TestPlanesAABB(_planes, cell.bounds)) continue;

                if (hasBounds) _visibleBounds.Encapsulate(cell.bounds);
                else _visibleBounds = cell.bounds;
                hasBounds = true;

                for (int b = 0; b < cell.batches.Length; b++) CollectBatch(ref cell.batches[b], _matrices[c][b], eye, tier);
            }
        }

        private void CollectBatch(ref VegetationData.Batch batch, Matrix4x4[] matrices, Vector3 eye, int tier)
        {
            float[] sqrLodDistances = _sqrLodDistances[batch.prototype];
            Matrix4x4[][] visible = _visible[batch.prototype];
            int[] counts = _visibleCounts[batch.prototype];
            int count = batch.countPerTier[tier - 1];
            for (int i = 0; i < count; i++)
            {
                ref VegetationData.Instance instance = ref batch.instances[i];
                float sqrDistance = (instance.position - eye).sqrMagnitude / (instance.scale * instance.scale);
                for (int l = 0; l < sqrLodDistances.Length; l++)
                {
                    if (sqrDistance > sqrLodDistances[l]) continue;

                    visible[l][counts[l]++] = matrices[i];
                    break;
                }
            }
        }

        private void Draw(Camera camera)
        {
            LastInstanceCount = 0;
            LastCallCount = 0;
            for (int p = 0; p < data.prototypes.Length; p++)
            {
                ref VegetationData.Prototype prototype = ref data.prototypes[p];
                var renderParams = new RenderParams(prototype.material)
                {
                    camera = camera,
                    layer = gameObject.layer,
                    worldBounds = _visibleBounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    lightProbeUsage = LightProbeUsage.Off,
                };
                for (int l = 0; l < prototype.lodMeshes.Length; l++)
                {
                    int count = _visibleCounts[p][l];
                    LastInstanceCount += count;
                    for (int start = 0; start < count; start += MaxInstancesPerCall)
                    {
                        Graphics.RenderMeshInstanced(renderParams, prototype.lodMeshes[l], 0, _visible[p][l],
                            Mathf.Min(MaxInstancesPerCall, count - start), start);
                        LastCallCount++;
                    }
                }
            }
        }

        /// <summary>Đổi tỉ lệ màn hình của LODGroup thành khoảng cách, theo cùng công thức và LOD Bias của Unity.</summary>
        private void UpdateLodDistances(Camera camera)
        {
            float lodBias = Mathf.Max(QualitySettings.lodBias, minLodBias);
            float halfTan = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _maxDistance = 0f;
            for (int p = 0; p < _sqrLodDistances.Length; p++)
            {
                ref VegetationData.Prototype prototype = ref data.prototypes[p];
                for (int l = 0; l < prototype.lodScreenHeights.Length; l++)
                {
                    float distance = prototype.size * lodBias / (2f * halfTan * prototype.lodScreenHeights[l]);
                    _sqrLodDistances[p][l] = distance * distance;
                    _maxDistance = Mathf.Max(_maxDistance, distance * _maxScales[p]);
                }
            }
        }

        private int CurrentTier()
        {
            if (tierPerQuality == null || tierPerQuality.Length == 0) return VegetationData.TierCount;

            int level = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, tierPerQuality.Length - 1);
            return Mathf.Clamp(tierPerQuality[level], 1, VegetationData.TierCount);
        }
    }
}
