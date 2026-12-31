using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor.Environment
{
    /// <summary>
    /// Đặt static cho môi trường của map. Chỉ thêm cờ, không gỡ cờ đang có. Bỏ qua cây cỏ dùng shader gió, hiệu ứng hạt và các object có script.
    /// Chạy lại sau khi thêm đồ vào map hoặc dựng lại nhà, mặt đất.
    /// </summary>
    public static class EnvironmentStatic
    {
        private const string MapRootName = "ELEMENTIA_MAP";
        private const string WindShaderPrefix = "Shader Graphs/Vegetation";
        private const string EditorOnlyTag = "EditorOnly";
        private const StaticEditorFlags Occlusion = StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;

        [MenuItem("Tools/Elementia/Environment/Mark Static")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Static] Hãy thoát Play Mode trước.");
                return;
            }
            Scene scene = SceneManager.GetActiveScene();
            GameObject root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == MapRootName);
            if (root == null)
            {
                Debug.LogError($"[Static] Scene đang mở không có {MapRootName}.");
                return;
            }

            Undo.SetCurrentGroupName("Mark Environment Static");
            int changed = 0, wind = 0;
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (UsesWind(renderer))
                {
                    wind++;
                    continue;
                }
                if (IsDynamic(renderer.transform)) continue;

                StaticEditorFlags current = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
                StaticEditorFlags flags = current | Occlusion;
                if (CanBatch(renderer)) flags |= StaticEditorFlags.BatchingStatic;
                if (flags == current) continue;

                Undo.RecordObject(renderer.gameObject, "Mark Environment Static");
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags);
                changed++;
            }
            if (changed > 0) EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[Static] Đã đặt static thêm cho {changed} renderer, bỏ qua {wind} renderer cây cỏ có gió.");
        }

        private static bool UsesWind(Renderer renderer) =>
            renderer.sharedMaterials.Any(m => m != null && m.shader != null && m.shader.name.StartsWith(WindShaderPrefix));

        /// <summary>Vật do script, animation hoặc vật lý điều khiển thì có thể di chuyển.</summary>
        private static bool IsDynamic(Transform transform)
        {
            for (Transform t = transform; t != null; t = t.parent)
            {
                if (t.CompareTag(EditorOnlyTag)) return true;
                if (t.TryGetComponent(out MonoBehaviour _) || t.TryGetComponent(out Animator _) || t.TryGetComponent(out UnityEngine.Animation _)
                    || t.TryGetComponent(out Rigidbody _) || t.TryGetComponent(out ParticleSystem _)) return true;
            }
            return false;
        }

        /// <summary>
        /// Mesh có LOD tự động (núi) mà gộp tĩnh thì không đổi LOD được, làm tăng số tam giác.
        /// Renderer đang tắt chỉ là bản gốc đã được thay, gộp vào chỉ tốn bộ nhớ.
        /// </summary>
        private static bool CanBatch(MeshRenderer renderer)
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) return false;
            return renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null && filter.sharedMesh.lodCount <= 1;
        }
    }
}
