using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor.Audio
{
    /// <summary>
    /// Đặt vùng nhạc nền, tiếng môi trường và nguồn âm suối, dung nham vào Elementia_Map.
    /// Mọi thứ nằm dưới ---AUDIO---, chạy lại sẽ dựng lại từ đầu nhóm này và không đụng phần khác của map.
    /// </summary>
    public static class MapAudioBuilder
    {
        private const string MapScenePath = "Assets/_Project/01_Scenes/Map/Elementia_Map.unity";
        private const string RootName = "---AUDIO---";
        private const float SampleSpacing = 3f;

        private const float MusicVolume = 0.4f;
        private const float AmbienceVolume = 0.3f;

        private static readonly string[] StreamObjects = { "Stream_Village" };
        private static readonly string[] LavaObjects =
        {
            "Lava_River_Main", "Lava_River_East", "Lava_River_South", "Lava_River_Main_LavaFall", "Arena_LavaMoat",
            "LavaPool_0", "LavaPool_1", "LavaPool_2", "LavaPool_3", "LavaPool_4"
        };

        [MenuItem("Tools/Audio/Setup Map Audio")]
        public static void SetupMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Debug.Log(Setup());
        }

        public static string Setup()
        {
            Scene map = SceneManager.GetSceneByPath(MapScenePath);
            if (!map.isLoaded) return "[Sound] [LỖI] Hãy mở Elementia_Map trước.";

            foreach (GameObject old in map.GetRootGameObjects().Where(go => go.name == RootName)) Object.DestroyImmediate(old);

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, map);
            root.AddComponent<WorldAudioDirector>();

            // Dải đảo nhỏ nối hai đảo (z từ -23 tới 25) không thuộc vùng nhạc nào nên giữ bài của đảo vừa rời.
            AudioClip village = LoadBgm("Village Watch");
            AudioClip volcano = LoadBgm("Volcano");
            AddZone(root, "Music_VillageIsland", AudioZoneLayer.Music, village, MusicVolume, 0, -140f, 140f, 25f, 250f);
            AddZone(root, "Music_VolcanoIsland", AudioZoneLayer.Music, volcano, MusicVolume, 0, -145f, 145f, -210f, -23f);

            AddZone(root, "Amb_Jungle", AudioZoneLayer.Ambience, LoadAmbience("amb_jungle"), AmbienceVolume, 0, -140f, 140f, 25f, 250f);
            AddZone(root, "Amb_Wilds", AudioZoneLayer.Ambience, LoadAmbience("amb_village"), AmbienceVolume, 1, -30f, 40f, -23f, 57f);
            AddZone(root, "Amb_Village", AudioZoneLayer.Ambience, LoadAmbience("amb_village"), AmbienceVolume, 1, -62f, 63f, 57f, 157f);
            AddZone(root, "Amb_Swamp", AudioZoneLayer.Ambience, LoadAmbience("amb_swamp"), AmbienceVolume, 2, -118f, -58f, 48f, 97f);
            AddZone(root, "Amb_Volcano", AudioZoneLayer.Ambience, LoadAmbience("amb_volcano"), AmbienceVolume, 0, -145f, 145f, -210f, -23f);

            var report = new StringBuilder("[Sound] Đã dựng vùng âm thanh. ");
            AddEmitter(root, "Emitter_Stream", LoadAmbience("amb_stream"), 0.5f, 22f, StreamObjects, map, report);
            AddEmitter(root, "Emitter_Lava", LoadAmbience("amb_lava"), 0.4f, 26f, LavaObjects, map, report);

            EditorSceneManager.MarkSceneDirty(map);
            EditorSceneManager.SaveScene(map);
            return report.ToString();
        }

        private static AudioClip LoadBgm(string name) => Load($"{SoundContentBuilder.BgmFolder}/{name}.wav");
        private static AudioClip LoadAmbience(string name) => Load($"{SoundContentBuilder.SfxFolder}/F_MoiTruong/{name}.wav");

        private static AudioClip Load(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogError($"[Sound] Không thấy {path}");
            return clip;
        }

        private static void AddZone(GameObject root, string name, AudioZoneLayer layer, AudioClip clip, float volume, int priority,
            float minX, float maxX, float minZ, float maxZ)
        {
            var zone = new GameObject(name).AddComponent<AudioZone>();
            zone.transform.SetParent(root.transform, false);
            zone.transform.position = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
            zone.Layer = layer;
            zone.Clip = clip;
            zone.Volume = volume;
            zone.Priority = priority;
            zone.Size = new Vector2(maxX - minX, maxZ - minZ);
        }

        private static void AddEmitter(GameObject root, string name, AudioClip clip, float volume, float maxDistance,
            string[] objectNames, Scene map, StringBuilder report)
        {
            Vector3[] points = SamplePoints(objectNames, map, report);
            var emitterObject = new GameObject(name);
            emitterObject.transform.SetParent(root.transform, false);
            if (points.Length > 0) emitterObject.transform.position = points[0];

            var source = emitterObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.spread = 90f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3f;
            source.maxDistance = maxDistance;
            emitterObject.AddComponent<AmbientEmitter>().SetPoints(points);
            report.Append($"{name}: {points.Length} điểm. ");
        }

        /// <summary>Lấy một đỉnh mesh cho mỗi ô lưới, đủ dày để âm bám theo khúc uốn của sông.</summary>
        private static Vector3[] SamplePoints(string[] objectNames, Scene map, StringBuilder report)
        {
            var cells = new Dictionary<Vector3Int, Vector3>();
            List<MeshFilter> filters = map.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<MeshFilter>(true)).ToList();
            foreach (string objectName in objectNames)
            {
                MeshFilter filter = filters.FirstOrDefault(candidate => candidate.name == objectName);
                if (filter == null)
                {
                    report.Append($"[LỖI] Không thấy {objectName}. ");
                    continue;
                }

                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    Vector3 point = filter.transform.TransformPoint(vertex);
                    Vector3Int cell = Vector3Int.FloorToInt(point / SampleSpacing);
                    if (!cells.ContainsKey(cell)) cells.Add(cell, point);
                }
            }
            return cells.Values.ToArray();
        }
    }
}
