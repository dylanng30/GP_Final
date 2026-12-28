using System.Collections.Generic;
using Dylanng;
using Game.Data.GameMode;
using Game.Managers;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>
    /// Dải mũi tên nằm trên mặt đất dẫn từ hero tới mục tiêu nhiệm vụ, chảy về phía cần đi.
    /// Chỉ vẽ đoạn đầu để không rối màn hình. Ẩn khi giao tranh, trừ khi hero đang tự chạy.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class QuestPathView : MonoBehaviour
    {
        private const float PointSpacing = 0.75f;
        private const float GroundProbeHeight = 3f;
        private const float GroundProbeDistance = 8f;

        [SerializeField] private float visibleLength = 40f;
        [SerializeField] private float startOffset = 1.2f;
        [SerializeField] private float width = 1.1f;
        [SerializeField] private float arrowSpacing = 1.4f;
        [Tooltip("Hình con đường của map nổi cao hơn collider mặt đất khoảng 0,2 m, thấp hơn mức đó thì dải bị che")]
        [SerializeField] private float heightAboveGround = 0.38f;
        [Tooltip("Số mũi tên chảy qua mỗi giây")]
        [SerializeField] private float flowSpeed = 1.2f;
        [Tooltip("Độ dài đoạn mờ dần ở hai đầu")]
        [SerializeField] private float fadeLength = 4f;

        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _triangles = new List<int>();

        private Mesh _mesh;
        private MeshRenderer _renderer;
        private float _pathLength;
        private int _groundMask;

        private void Awake()
        {
            _mesh = new Mesh { name = "QuestPath" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = GetComponent<MeshRenderer>();
            _groundMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Hero", "Monster");
        }

        private void OnDestroy() => Destroy(_mesh);

        private void LateUpdate()
        {
            _points.Clear();
            if (ShouldShow()) CollectPoints(QuestManager.Current.Navigator.Path);

            _renderer.enabled = _points.Count > 1;
            if (_renderer.enabled) BuildMesh();
        }

        private static bool ShouldShow()
        {
            QuestManager quests = QuestManager.Current;
            if (quests == null || quests.Navigator == null || quests.Party.GetActiveHero() == null || quests.Dialogue.IsOpen) return false;

            return quests.Navigator.IsRunning || ServiceLocator.Get<GameModeManager>().CurrentMode != GameModeType.Combat;
        }

        /// <summary>Chia đường thành các điểm cách đều rồi đặt từng điểm lên mặt đất, để dải bám theo dốc.</summary>
        private void CollectPoints(IReadOnlyList<Vector3> path)
        {
            Vector3 previous = QuestManager.Current.Party.GetActiveHero().transform.position;
            _pathLength = 0f;
            float next = startOffset;

            foreach (Vector3 corner in path)
            {
                float length = Vector3.Distance(previous, corner);
                while (next <= _pathLength + length && next <= visibleLength)
                {
                    _points.Add(SnapToGround(Vector3.Lerp(previous, corner, (next - _pathLength) / length)));
                    next += PointSpacing;
                }
                _pathLength += length;
                previous = corner;
            }
        }

        private Vector3 SnapToGround(Vector3 point)
        {
            Vector3 origin = point + Vector3.up * GroundProbeHeight;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundProbeDistance, _groundMask, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.point.y - point.y) < 1f)
            {
                point = hit.point;
            }
            return point + Vector3.up * heightAboveGround;
        }

        private void BuildMesh()
        {
            _vertices.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();

            float drawnLength = (_points.Count - 1) * PointSpacing;
            for (int i = 0; i < _points.Count; i++)
            {
                Vector3 direction = _points[Mathf.Min(i + 1, _points.Count - 1)] - _points[Mathf.Max(i - 1, 0)];
                Vector3 side = Vector3.Cross(Vector3.up, direction).normalized * (width * 0.5f);
                _vertices.Add(_points[i] - side);
                _vertices.Add(_points[i] + side);

                // Tính theo quãng đường còn lại tới đích, để mũi tên không trượt theo chân hero khi hero chạy.
                float travelled = i * PointSpacing;
                float u = (startOffset + travelled - _pathLength) / arrowSpacing - Time.time * flowSpeed % 1f;
                _uvs.Add(new Vector2(u, 0f));
                _uvs.Add(new Vector2(u, 1f));

                float alpha = Mathf.Clamp01(Mathf.Min(travelled, drawnLength - travelled) / Mathf.Min(fadeLength, drawnLength * 0.5f));
                var color = new Color(1f, 1f, 1f, alpha);
                _colors.Add(color);
                _colors.Add(color);

                if (i == _points.Count - 1) break;
                int v = i * 2;
                _triangles.Add(v);
                _triangles.Add(v + 2);
                _triangles.Add(v + 1);
                _triangles.Add(v + 1);
                _triangles.Add(v + 2);
                _triangles.Add(v + 3);
            }

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
            _mesh.RecalculateBounds();
        }
    }
}
