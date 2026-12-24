using System;
using Game.Combat.Abilities;
using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Combat.Feedback
{
    /// <summary>
    /// Vùng cảnh báo dưới đất, lấp đầy dần trong thời gian cast rồi mờ đi.
    /// Hình tròn nằm yên tại điểm ngắm. Hình quạt và dải thẳng xuất phát từ người thi triển và đi theo họ,
    /// vì đòn đánh cũng tính từ vị trí của họ lúc ra tay.
    /// Mặt lưới uốn theo địa hình để gờ đất, bậc thềm không che mất vùng cảnh báo.
    /// </summary>
    public class GroundTelegraph : MonoBehaviour
    {
        private const float FadeOutDuration = 0.18f;
        private const float GroundOffset = 0.04f;
        private const float GroundProbeHeight = 3f;
        private const float GroundProbeDistance = 8f;

        // Lưới uốn theo đất: số ô mỗi cạnh, và độ lệch cao tối đa so với tâm để không leo lên cột hay tụt xuống vực.
        private const int GridCells = 16;
        private const float MaxGroundStep = 1.2f;
        private const float ReplaceDistance = 0.05f;
        private const float ReplaceAngle = 1f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int ShapeId = Shader.PropertyToID("_Shape");
        private static readonly int HalfAngleId = Shader.PropertyToID("_HalfAngle");
        private static readonly int SizeId = Shader.PropertyToID("_Size");
        private static readonly RaycastHit[] GroundHits = new RaycastHit[8];

        private readonly Vector3[] _vertices = new Vector3[(GridCells + 1) * (GridCells + 1)];
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _block;
        private AbilityTelegraph _shape;
        private Vector3 _placedPoint;
        private Vector3 _placedDirection;
        private float _elapsed;
        private float _duration;
        private Action<GroundTelegraph> _onFinished;

        public GameObject Caster { get; private set; }

        public static GroundTelegraph Create(Material material, Transform parent)
        {
            var quad = new GameObject("GroundTelegraph");
            quad.transform.SetParent(parent, false);

            var telegraph = quad.AddComponent<GroundTelegraph>();
            telegraph._mesh = telegraph.CreateGrid();
            quad.AddComponent<MeshFilter>().sharedMesh = telegraph._mesh;
            telegraph._renderer = quad.AddComponent<MeshRenderer>();
            telegraph._renderer.sharedMaterial = material;
            telegraph._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            telegraph._renderer.receiveShadows = false;
            telegraph._block = new MaterialPropertyBlock();
            quad.SetActive(false);
            return telegraph;
        }

        /// <summary>Vòng tròn nằm yên tại một điểm.</summary>
        public void Show(GameObject caster, Vector3 point, float radius, float duration, Color color, Action<GroundTelegraph> onFinished)
        {
            transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
            Place(point, Vector3.forward, 0f);
            Begin(caster, default, duration, color, onFinished);
        }

        /// <summary>Hình quạt hoặc dải thẳng trước mặt người thi triển.</summary>
        public void ShowFromCaster(GameObject caster, AbilityTelegraph shape, Vector3 direction, float duration, Color color, Action<GroundTelegraph> onFinished)
        {
            transform.localScale = shape.Shape == TelegraphShape.Line
                ? new Vector3(shape.Width, shape.Length, 1f)
                : new Vector3(shape.Length * 2f, shape.Length * 2f, 1f);
            Place(caster.transform.position, direction, ForwardOffset(shape));
            Begin(caster, shape, duration, color, onFinished);
        }

        /// <summary>Tắt sớm: bỏ qua phần còn lại và mờ đi ngay.</summary>
        public void Dismiss()
        {
            _elapsed = Mathf.Max(_elapsed, _duration);
        }

        private void Begin(GameObject caster, AbilityTelegraph shape, float duration, Color color, Action<GroundTelegraph> onFinished)
        {
            Caster = caster;
            _shape = shape;
            _elapsed = 0f;
            _duration = Mathf.Max(0.05f, duration);
            _onFinished = onFinished;

            _block.Clear();
            _block.SetColor(BaseColorId, color);
            _block.SetColor(FillColorId, Color.Lerp(color, Color.black, 0.25f));
            _block.SetFloat(ProgressId, 0f);
            _block.SetFloat(FadeId, 1f);
            _block.SetFloat(ShapeId, (float)shape.Shape);
            _block.SetFloat(HalfAngleId, shape.Angle * 0.5f * Mathf.Deg2Rad);
            _block.SetVector(SizeId, transform.localScale);
            _renderer.SetPropertyBlock(_block);

            gameObject.SetActive(true);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;

            // Người thi triển có thể bị đẩy nhẹ khi trúng đòn, vùng đánh dời theo nên vùng cảnh báo cũng vậy.
            bool isCharging = _elapsed < _duration;
            if (isCharging && _shape.Shape != TelegraphShape.IndicatorCircle && Caster != null && HasCasterMoved())
            {
                Place(Caster.transform.position, Caster.transform.forward, ForwardOffset(_shape));
            }

            float progress = Mathf.Clamp01(_elapsed / _duration);
            float fade = 1f - Mathf.Clamp01((_elapsed - _duration) / FadeOutDuration);

            _block.SetFloat(ProgressId, progress);
            _block.SetFloat(FadeId, fade);
            _renderer.SetPropertyBlock(_block);

            if (fade > 0f) return;

            gameObject.SetActive(false);
            _onFinished?.Invoke(this);
        }

        /// <summary>Dải thẳng mọc từ chân người thi triển nên tâm quad nằm giữa dải. Hình quạt có tâm ngay tại chân.</summary>
        private static float ForwardOffset(AbilityTelegraph shape)
        {
            return shape.Shape == TelegraphShape.Line ? shape.Length * 0.5f : 0f;
        }

        private bool HasCasterMoved()
        {
            Transform caster = Caster.transform;
            return (caster.position - _placedPoint).sqrMagnitude > ReplaceDistance * ReplaceDistance
                || Vector3.Angle(caster.forward, _placedDirection) > ReplaceAngle;
        }

        private void Place(Vector3 point, Vector3 direction, float forwardOffset)
        {
            _placedPoint = point;
            _placedDirection = direction;
            direction.y = 0f;
            Quaternion facing = direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
            Vector3 center = point + facing * Vector3.forward * forwardOffset;
            center.y = FindGroundHeight(point) + GroundOffset;
            // Quad nằm ngửa: trục y của quad (uv.y) chỉ về phía trước.
            transform.SetPositionAndRotation(center, facing * Quaternion.Euler(90f, 0f, 0f));
            ConformToGround(center.y);
        }

        /// <summary>Đặt từng đỉnh lưới lên mặt đất. Trục z của lưới chỉ xuống đất nên đất cao hơn tâm có z âm.</summary>
        private void ConformToGround(float centerHeight)
        {
            for (int i = 0; i < _vertices.Length; i++)
            {
                Vector3 vertex = _vertices[i];
                vertex.z = 0f;
                Vector3 world = transform.TransformPoint(vertex);
                float height = FindGroundHeight(world, MaxGroundStep) + GroundOffset;
                vertex.z = Mathf.Abs(height - centerHeight) <= MaxGroundStep ? centerHeight - height : 0f;
                _vertices[i] = vertex;
            }
            _mesh.vertices = _vertices;
            _mesh.RecalculateBounds();
        }

        private Mesh CreateGrid()
        {
            const int side = GridCells + 1;
            var uvs = new Vector2[_vertices.Length];
            var triangles = new int[GridCells * GridCells * 6];
            for (int i = 0; i < _vertices.Length; i++)
            {
                var uv = new Vector2(i % side, i / side) / GridCells;
                uvs[i] = uv;
                _vertices[i] = new Vector3(uv.x - 0.5f, uv.y - 0.5f, 0f);
            }

            int index = 0;
            for (int row = 0; row < GridCells; row++)
            {
                for (int column = 0; column < GridCells; column++)
                {
                    int corner = row * side + column;
                    triangles[index++] = corner;
                    triangles[index++] = corner + side;
                    triangles[index++] = corner + 1;
                    triangles[index++] = corner + 1;
                    triangles[index++] = corner + side;
                    triangles[index++] = corner + side + 1;
                }
            }

            var mesh = new Mesh { name = "GroundTelegraph" };
            mesh.MarkDynamic();
            mesh.vertices = _vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            return mesh;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }

        /// <summary>Tìm mặt đất dưới điểm, bỏ qua collider của nhân vật.</summary>
        private static float FindGroundHeight(Vector3 point, float probeHeight = GroundProbeHeight)
        {
            Vector3 origin = point + Vector3.up * probeHeight;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, GroundHits, GroundProbeDistance, ~0, QueryTriggerInteraction.Ignore);

            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                if (GroundHits[i].collider.GetComponentInParent<ITargetable>() != null) continue;
                if (GroundHits[i].point.y > best) best = GroundHits[i].point.y;
            }
            return float.IsNegativeInfinity(best) ? point.y : best;
        }
    }
}
