using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor.Ground
{
    /// <summary>
    /// Cọ vẽ đất, cỏ, đá lên mặt đất đảo làng ngay trong Scene view. Mở bằng Tools > Elementia > Ground > Paint.
    /// Nét vẽ lưu ở RoadMask_Paint.png, tách khỏi đường sinh ra từ mesh nên chạy Build lại không mất.
    /// </summary>
    public sealed class GroundPaintWindow : EditorWindow
    {
        private enum Brush { Dirt, Grass, Rock, Erase }

        /// <summary>Số nét đang áp dụng. Unity Undo ghi lại số này, cửa sổ dựa vào đó để lùi hoặc tiến lịch sử nét.</summary>
        private sealed class HistoryState : ScriptableObject
        {
            public int strokeCount;
        }

        private sealed class Stroke
        {
            public RectInt area;
            public Color32[] before;
            public Color32[] after;
        }

        private const float MinRadius = 0.5f;
        private const float MaxRadius = 20f;
        private const int MaxHistory = 100;
        private const string PendingImportKey = "Game.GroundPaint.PendingImport";

        private static readonly int MaskId = Shader.PropertyToID("_RoadMask");
        private static readonly string[] BrushNames = { "Đất", "Cỏ", "Đá", "Tẩy" };
        private static readonly Color[] BrushColors =
        {
            new Color(0.95f, 0.65f, 0.3f), new Color(0.35f, 0.95f, 0.3f), new Color(0.75f, 0.75f, 0.8f), new Color(1f, 0.35f, 0.35f),
        };

        // Giá trị của lớp vẽ khi cọ phủ kín, xem GroundMask.Compose. Tẩy đưa lớp vẽ về rỗng để lộ lại mặt đất gốc.
        private static readonly Color32[] BrushTargets =
        {
            new Color32(255, 0, 0, 255), new Color32(0, 0, 255, 255), new Color32(0, 255, 0, 255), new Color32(0, 0, 0, 0),
        };

        [SerializeField] private Brush brush = Brush.Dirt;
        [SerializeField] private float radius = 2f;
        [SerializeField] private float strength = 1f;
        [SerializeField] private float softness = 0.5f;
        [SerializeField] private bool isPainting = true;

        private string _folder;
        private Vector2 _maskMin;
        private MeshRenderer[] _chunks;
        private Collider[] _ground;
        private Color32[] _road;
        private Color32[] _paint;       // đang hiển thị, gồm cả nét đang kéo
        private Color32[] _committed;   // trước khi bắt đầu nét đang kéo
        private float[] _coverage;      // độ phủ của nét đang kéo
        private Texture2D _preview;
        private MaterialPropertyBlock _block;

        private readonly List<Stroke> _history = new List<Stroke>();
        private HistoryState _state;
        private int _applied;
        private bool _isStroking;
        private Color32 _target;
        private Vector2 _lastDab;
        private RectInt _strokeArea;

        private bool IsReady => _paint != null && _preview != null;

        [MenuItem("Tools/Elementia/Ground/Paint")]
        public static void Open() => GetWindow<GroundPaintWindow>("Vẽ mặt đất").minSize = new Vector2(280f, 260f);

        internal static void SaveOpenWindow()
        {
            foreach (GroundPaintWindow window in Resources.FindObjectsOfTypeAll<GroundPaintWindow>()) window.SaveChanges();
        }

        internal static void ReloadOpenWindow()
        {
            foreach (GroundPaintWindow window in Resources.FindObjectsOfTypeAll<GroundPaintWindow>()) window.Load();
        }

        private void OnEnable()
        {
            saveChangesMessage = "Nét vẽ mặt đất chưa được lưu.";
            SceneView.duringSceneGui += OnSceneGUI;
            Undo.undoRedoPerformed += OnUndoRedo;
            AssemblyReloadEvents.beforeAssemblyReload += WriteBeforeReload;
            EditorSceneManager.sceneSaved += OnSceneSaved;
            EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            // Lúc này scene có thể chưa nạp xong sau khi biên dịch lại.
            EditorApplication.delayCall += Initialize;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            Undo.undoRedoPerformed -= OnUndoRedo;
            AssemblyReloadEvents.beforeAssemblyReload -= WriteBeforeReload;
            EditorSceneManager.sceneSaved -= OnSceneSaved;
            EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.delayCall -= Initialize;
            Unload();
        }

        private void Initialize()
        {
            if (this == null) return;

            // Nét vẽ được ghi ra file ngay trước khi biên dịch lại, giờ mới import được.
            string pending = SessionState.GetString(PendingImportKey, "");
            if (pending != "")
            {
                SessionState.EraseString(PendingImportKey);
                AssetDatabase.ImportAsset(GroundMask.PaintPath(pending));
                AssetDatabase.ImportAsset(GroundMask.MaskPath(pending));
            }
            Load();
        }

        // ---------------- Dữ liệu ----------------

        private void Load()
        {
            Unload();
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            Scene scene = SceneManager.GetActiveScene();
            Transform terrain = scene.GetRootGameObjects().Select(go => go.transform.Find("Terrain")).FirstOrDefault(t => t != null);
            Transform holder = terrain != null ? terrain.Find(GroundBuilder.GroundName) : null;
            var material = AssetDatabase.LoadAssetAtPath<Material>(GroundBuilder.MaterialPath);
            if (holder == null || material == null || string.IsNullOrEmpty(scene.path)) return;

            string folder = scene.path.Replace(".unity", "");
            _road = GroundMask.Load(GroundMask.BasePath(folder));
            if (_road == null) return;

            _folder = folder;
            _maskMin = material.GetVector("_MaskRect");
            _chunks = holder.GetComponentsInChildren<MeshRenderer>(true);
            _ground = GroundBuilder.IslandNames.Select(n => terrain.Find(n)).Where(t => t != null)
                .Select(t => t.GetComponent<Collider>()).Where(c => c != null).ToArray();
            _paint = GroundMask.Load(GroundMask.PaintPath(folder)) ?? new Color32[_road.Length];
            _committed = (Color32[])_paint.Clone();
            _coverage = new float[_paint.Length];

            _preview = new Texture2D(GroundMask.Size, GroundMask.Size, TextureFormat.RGBA32, false, true)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
            };
            _preview.SetPixels32(GroundMask.Compose(_road, _paint));
            _preview.Apply(false);
            _block = new MaterialPropertyBlock();
            _block.SetTexture(MaskId, _preview);
            foreach (MeshRenderer chunk in _chunks) chunk.SetPropertyBlock(_block);

            _state = CreateInstance<HistoryState>();
            _state.hideFlags = HideFlags.HideAndDontSave;
            _applied = 0;
            hasUnsavedChanges = false;
            Repaint();
            SceneView.RepaintAll();
        }

        private void Unload()
        {
            if (_chunks != null)
            {
                foreach (MeshRenderer chunk in _chunks)
                {
                    if (chunk != null) chunk.SetPropertyBlock(null);
                }
            }
            if (_preview != null) DestroyImmediate(_preview);
            if (_state != null)
            {
                Undo.ClearUndo(_state);
                DestroyImmediate(_state);
            }
            _history.Clear();
            LastStroke = 0;
            _isStroking = false;
            _chunks = null;
            _paint = null;
        }

        public override void SaveChanges()
        {
            EndStroke();
            if (IsReady && hasUnsavedChanges)
            {
                GroundMask.WritePng(GroundMask.PaintPath(_folder), _paint);
                AssetDatabase.ImportAsset(GroundMask.PaintPath(_folder));
                GroundMask.SaveComposite(_folder, _road, _paint);
            }
            base.SaveChanges();
        }

        public override void DiscardChanges()
        {
            hasUnsavedChanges = false;
            base.DiscardChanges();
        }

        /// <summary>Không import được asset giữa lúc biên dịch lại, nên chỉ ghi file rồi để <see cref="Initialize"/> import.</summary>
        private void WriteBeforeReload()
        {
            EndStroke();
            if (!IsReady || !hasUnsavedChanges) return;

            GroundMask.WritePng(GroundMask.PaintPath(_folder), _paint);
            GroundMask.WritePng(GroundMask.MaskPath(_folder), GroundMask.Compose(_road, _paint));
            SessionState.SetString(PendingImportKey, _folder);
            hasUnsavedChanges = false;
        }

        private void OnSceneSaved(Scene scene) => SaveChanges();

        private void OnSceneChanged(Scene previous, Scene next)
        {
            SaveChanges();
            Load();
        }

        private void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) SaveChanges();
            else if (change == PlayModeStateChange.EnteredEditMode) Load();
        }

        // ---------------- Nét vẽ ----------------

        private void BeginStroke(Vector2 position, Brush strokeBrush)
        {
            _isStroking = true;
            _target = BrushTargets[(int)strokeBrush];
            _strokeArea = default;
            _lastDab = position;
            Dab(position);
            _preview.Apply(false);
        }

        private void ContinueStroke(Vector2 position)
        {
            float spacing = Mathf.Max(0.1f, radius * 0.2f);
            float distance = Vector2.Distance(_lastDab, position);
            int count = Mathf.FloorToInt(distance / spacing);
            if (count == 0) return;

            Vector2 start = _lastDab;
            for (int i = 1; i <= count; i++) Dab(Vector2.Lerp(start, position, i * spacing / distance));
            _lastDab = Vector2.Lerp(start, position, count * spacing / distance);
            _preview.Apply(false);
        }

        private void EndStroke()
        {
            if (!_isStroking) return;

            _isStroking = false;
            if (_strokeArea.width <= 0 || _strokeArea.height <= 0) return;

            var stroke = new Stroke { area = _strokeArea, before = Copy(_committed, _strokeArea), after = Copy(_paint, _strokeArea) };
            Paste(_committed, _strokeArea, stroke.after);
            foreach (int i in Indices(_strokeArea)) _coverage[i] = 0f;

            // Vẽ tiếp sau khi Undo thì các nét đã lùi không còn làm lại được nữa.
            int kept = Mathf.Clamp(_history.Count - (LastStroke - _applied), 0, _history.Count);
            _history.RemoveRange(kept, _history.Count - kept);
            _history.Add(stroke);
            if (_history.Count > MaxHistory) _history.RemoveAt(0);

            Undo.IncrementCurrentGroup();
            Undo.RecordObject(_state, "Vẽ mặt đất");
            _state.strokeCount = ++_applied;
            LastStroke = _applied;
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            hasUnsavedChanges = true;
        }

        /// <summary>Số thứ tự của nét cuối cùng trong <see cref="_history"/>.</summary>
        private int LastStroke { get; set; }

        private void OnUndoRedo()
        {
            if (!IsReady || _state == null || _state.strokeCount == _applied) return;

            int first = LastStroke - _history.Count;
            while (_applied > _state.strokeCount && _applied > first)
            {
                Stroke stroke = _history[_applied - first - 1];
                Apply(stroke.area, stroke.before);
                _applied--;
            }
            while (_applied < _state.strokeCount && _applied < LastStroke)
            {
                Stroke stroke = _history[_applied - first];
                Apply(stroke.area, stroke.after);
                _applied++;
            }
            // Nét quá cũ đã bị bỏ khỏi lịch sử thì không lùi thêm được.
            _applied = _state.strokeCount;
            _preview.Apply(false);
            hasUnsavedChanges = true;
            SceneView.RepaintAll();
        }

        private void Apply(RectInt area, Color32[] pixels)
        {
            Paste(_paint, area, pixels);
            Paste(_committed, area, pixels);
            UpdatePreview(area);
        }

        /// <summary>Trong một nét, chỗ cọ đi qua nhiều lần không đậm hơn Độ mạnh đã chọn.</summary>
        private void Dab(Vector2 position)
        {
            Vector2 center = (position - _maskMin) * GroundMask.PixelsPerMeter;
            float pixelRadius = radius * GroundMask.PixelsPerMeter;
            var min = Vector2Int.Max(Vector2Int.zero, Vector2Int.FloorToInt(center - Vector2.one * pixelRadius));
            var max = Vector2Int.Min(Vector2Int.one * GroundMask.Size, Vector2Int.CeilToInt(center + Vector2.one * pixelRadius));
            if (min.x >= max.x || min.y >= max.y) return;

            var area = new RectInt(min, max - min);
            float inner = 1f - Mathf.Max(softness, 0.02f);
            foreach (int i in Indices(area))
            {
                var pixel = new Vector2(i % GroundMask.Size + 0.5f, i / GroundMask.Size + 0.5f);
                float falloff = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, 1f, Vector2.Distance(pixel, center) / pixelRadius));
                float coverage = falloff * strength;
                if (coverage <= _coverage[i]) continue;

                _coverage[i] = coverage;
                _paint[i] = Color32.Lerp(_committed[i], _target, coverage);
            }
            UpdatePreview(area);

            if (_strokeArea.width == 0) _strokeArea = area;
            else _strokeArea.SetMinMax(Vector2Int.Min(_strokeArea.min, area.min), Vector2Int.Max(_strokeArea.max, area.max));
        }

        private void UpdatePreview(RectInt area)
        {
            var pixels = new Color32[area.width * area.height];
            int next = 0;
            foreach (int i in Indices(area)) pixels[next++] = GroundMask.Compose(_road[i], _paint[i]);
            _preview.SetPixels32(area.x, area.y, area.width, area.height, pixels);
        }

        private static IEnumerable<int> Indices(RectInt area)
        {
            for (int y = area.yMin; y < area.yMax; y++)
            {
                for (int x = area.xMin; x < area.xMax; x++) yield return y * GroundMask.Size + x;
            }
        }

        private static Color32[] Copy(Color32[] source, RectInt area) => Indices(area).Select(i => source[i]).ToArray();

        private static void Paste(Color32[] target, RectInt area, Color32[] pixels)
        {
            int next = 0;
            foreach (int i in Indices(area)) target[i] = pixels[next++];
        }

        // ---------------- Giao diện ----------------

        private void OnGUI()
        {
            if (!IsReady)
            {
                EditorGUILayout.HelpBox(EditorApplication.isPlayingOrWillChangePlaymode
                    ? "Thoát Play Mode để vẽ."
                    : "Mở scene Elementia_Map và chạy Tools > Elementia > Ground > Build trước khi vẽ.", MessageType.Info);
                if (GUILayout.Button("Thử lại")) Load();
                return;
            }

            EditorGUI.BeginChangeCheck();
            isPainting = GUILayout.Toggle(isPainting, isPainting ? "Đang vẽ" : "Bật cọ", "Button", GUILayout.Height(28f));
            EditorGUILayout.Space();
            brush = (Brush)GUILayout.Toolbar((int)brush, BrushNames, GUILayout.Height(26f));
            radius = EditorGUILayout.Slider("Bán kính (m)", radius, MinRadius, MaxRadius);
            strength = EditorGUILayout.Slider("Độ mạnh", strength, 0.05f, 1f);
            softness = EditorGUILayout.Slider("Độ mềm viền", softness, 0f, 1f);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

            EditorGUILayout.HelpBox("Kéo chuột trái để vẽ. Giữ Shift để tẩy. Phím [ và ] đổi bán kính. Ctrl+Z để hoàn tác.\n"
                + "Tẩy chỉ xóa nét vẽ tay, đường gốc hiện lại như cũ.", MessageType.None);
            using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
            {
                if (GUILayout.Button(hasUnsavedChanges ? "Lưu nét vẽ" : "Đã lưu")) SaveChanges();
            }
        }

        private void OnSceneGUI(SceneView view)
        {
            if (!isPainting || !IsReady || EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null) return;

            Event current = Event.current;
            int control = GUIUtility.GetControlID("GroundPaint".GetHashCode(), FocusType.Passive);
            EventType type = current.GetTypeForControl(control);

            if (type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(control);
                return;
            }
            // Thả chuột ngoài mặt đất vẫn phải kết thúc nét.
            if (_isStroking && (type == EventType.MouseUp || current.rawType == EventType.MouseUp))
            {
                EndStroke();
                GUIUtility.hotControl = 0;
                current.Use();
                Repaint();
                return;
            }
            if (type == EventType.KeyDown && (current.keyCode == KeyCode.LeftBracket || current.keyCode == KeyCode.RightBracket))
            {
                radius = Mathf.Clamp(radius * (current.keyCode == KeyCode.RightBracket ? 1.15f : 1f / 1.15f), MinRadius, MaxRadius);
                current.Use();
                Repaint();
                view.Repaint();
                return;
            }
            if (type == EventType.MouseMove) view.Repaint();
            if (!TryPick(current.mousePosition, out RaycastHit hit)) return;

            Brush active = current.shift ? Brush.Erase : brush;
            if (type == EventType.Repaint) DrawBrush(hit, active);

            var position = new Vector2(hit.point.x, hit.point.z);
            if (type == EventType.MouseDown && current.button == 0 && !current.alt && HandleUtility.nearestControl == control)
            {
                GUIUtility.hotControl = control;
                BeginStroke(position, active);
                current.Use();
            }
            else if (type == EventType.MouseDrag && _isStroking)
            {
                ContinueStroke(position);
                current.Use();
                view.Repaint();
            }
        }

        /// <summary>Chỉ dò mặt đất, nên nhà và cây không chắn cọ.</summary>
        private bool TryPick(Vector2 mousePosition, out RaycastHit nearest)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);
            nearest = default;
            bool isHit = false;
            foreach (Collider ground in _ground)
            {
                if (ground == null || !ground.Raycast(ray, out RaycastHit hit, 2000f)) continue;
                if (isHit && hit.distance >= nearest.distance) continue;

                nearest = hit;
                isHit = true;
            }
            return isHit;
        }

        private void DrawBrush(RaycastHit hit, Brush active)
        {
            Color color = BrushColors[(int)active];
            Handles.color = color;
            Handles.DrawWireDisc(hit.point, Vector3.up, radius, 2f);
            color.a = 0.45f;
            Handles.color = color;
            Handles.DrawWireDisc(hit.point, Vector3.up, radius * (1f - softness));
            color.a = 0.12f;
            Handles.color = color;
            Handles.DrawSolidDisc(hit.point, Vector3.up, radius);
        }
    }
}
