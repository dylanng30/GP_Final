using System.Collections.Generic;
using Dylanng;
using Game.Events;
using Game.Gameplay.Controllers;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using Game.Monster;
using Game.Utilities;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>
    /// Nối <see cref="QuestLog"/> với scene: nạp và lưu tiến độ, dò địa điểm, cập nhật NPC và vật nhiệm vụ.
    /// Mỗi map có một QuestManager. Scene không có thì HUD ẩn phần nhiệm vụ.
    /// </summary>
    public sealed class QuestManager : MonoBehaviour
    {
        private const float PollInterval = 0.25f;

        [SerializeField] private QuestDatabaseSO database;

        [Tooltip("Tắt để đi lại tự do khắp map khi thử nghiệm")]
        [SerializeField] private bool gatesEnabled = true;

        [Tooltip("Tắt để mỗi lần Play đều chơi lại từ Q001 và không ghi vào save")]
        [SerializeField] private bool useSave = true;

        private readonly List<string> _occupiedLocations = new List<string>();
        private QuestSignalSource _signals;
        private MonsterInstance[] _monsters;
        private float _pollTimer;
        private bool _hasBegun;

        public static QuestManager Current { get; private set; }

        public QuestDatabaseSO Database => database;
        public QuestLog Log { get; private set; }
        public QuestDialogueDirector Dialogue { get; private set; }
        public PartyCombatManager Party { get; private set; }
        public QuestNavigator Navigator { get; private set; }
        public IReadOnlyList<MonsterInstance> Monsters => _monsters;
        public bool GatesEnabled => gatesEnabled;

        private void Awake()
        {
            Current = this;
        }

        private void Start()
        {
            Party = ServiceLocator.Get<PartyCombatManager>();
            if (Party == null)
            {
                Debug.LogError("[QuestManager] Hãy vào map qua Bootstrapper (Tools/Elementia/Play Prototype).");
                enabled = false;
                return;
            }

            _monsters = FindObjectsByType<MonsterInstance>();
            Log = new QuestLog(database.Quests, Load(), () => Random.value);
            Log.Changed += OnLogChanged;
            Log.Started += OnQuestStarted;
            Log.Completed += OnQuestCompleted;
            Log.Failed += OnQuestFailed;

            Dialogue = new QuestDialogueDirector(this);
            _signals = new QuestSignalSource(this);
            gameObject.AddComponent<QuestInteractor>();
            Navigator = gameObject.AddComponent<QuestNavigator>();
            _ = new QuestGuestJoiner(this);
        }

        private void OnDestroy()
        {
            _signals?.Dispose();
            Dialogue?.Dispose();
            if (Current != this) return;

            // Lưu cả đồng hồ của nhiệm vụ có giờ, vốn không được lưu từng giây.
            if (_hasBegun) Save();
            Current = null;
            EventBus.Publish(new QuestLogChangedEvent());
        }

        private void Update()
        {
            HeroInstance hero = Party.GetActiveHero();
            if (hero == null) return;

            if (!_hasBegun) Begin();
            if (Dialogue.IsOpen) return;

            _pollTimer -= Time.deltaTime;
            if (_pollTimer <= 0f)
            {
                _pollTimer = PollInterval;
                Poll(hero);
            }
            Log.Tick(Time.deltaTime, _occupiedLocations);
        }

        private void Begin()
        {
            _hasBegun = true;
            RefreshWorld();
            Log.Refresh();
            EventBus.Publish(new QuestLogChangedEvent());
        }

        /// <summary>Những việc là trạng thái chứ không phải sự kiện, nên phải hỏi lại đều đặn.</summary>
        private void Poll(HeroInstance hero)
        {
            CollectLocations(hero.transform.position, _occupiedLocations);
            if (!hero.IsDead)
            {
                foreach (string location in _occupiedLocations.ToArray()) Log.Raise(new QuestSignal(QuestSignalType.Reach, location));
            }

            ITargetable target = hero.GetComponent<PlayerTargetingSystem>().CurrentTarget;
            if (target != null && !target.IsDead && target.Transform.TryGetComponent(out MonsterInstance monster))
            {
                Log.Raise(new QuestSignal(QuestSignalType.TargetEnemy, monster.EnemyId));
            }

            _signals.PollSynergy();
            ReviveNeededBosses();
        }

        public static void CollectLocations(Vector3 point, ICollection<string> results)
        {
            results.Clear();
            foreach (QuestLocation location in QuestWorld.Locations)
            {
                if (location.Contains(point)) results.Add(location.LocationId);
            }
        }

        /// <summary>Boss không tự hồi sinh. Nếu đã bị hạ trước khi có nhiệm vụ thì dựng lại để nhiệm vụ không bị kẹt.</summary>
        private void ReviveNeededBosses()
        {
            foreach (QuestSO quest in Log.RunningQuests)
            {
                foreach (var (objective, _) in Log.GetCurrentObjectives(quest))
                {
                    if (objective.Type != ObjectiveType.Kill || string.IsNullOrEmpty(objective.TargetId)) continue;

                    foreach (MonsterInstance monster in _monsters)
                    {
                        if (monster != null && monster.EnemyId == objective.TargetId && monster.IsGoneForGood) monster.RespawnNow();
                    }
                }
            }
        }

        private void RefreshWorld()
        {
            foreach (QuestNpc npc in QuestWorld.Npcs) npc.Refresh(Log);
            foreach (QuestInteractable item in QuestWorld.Objects) item.Refresh(Log);
        }

        #region --- EVENTS ---
        private void OnLogChanged()
        {
            RefreshWorld();
            Save();
            EventBus.Publish(new QuestLogChangedEvent());
        }

        private static void OnQuestStarted(QuestSO quest) =>
            EventBus.Publish(new QuestToastEvent("Nhiệm vụ mới", quest.Title));

        private static void OnQuestFailed(QuestSO quest) =>
            EventBus.Publish(new QuestToastEvent("Nhiệm vụ thất bại", quest.Title + "\nCó thể nhận lại ngay"));

        private static void OnQuestCompleted(QuestSO quest, QuestReward reward) =>
            EventBus.Publish(new QuestToastEvent("Hoàn thành nhiệm vụ", quest.Title + "\n" + QuestText.Describe(reward)));
        #endregion

        #region --- SAVE ---
        private QuestSaveData Load()
        {
            var storage = ServiceLocator.Get<IDataStorageService>();
            return useSave
                ? storage.Load(Constants.QUEST_KEY, StorageType.PlayerPrefs, new QuestSaveData())
                : new QuestSaveData();
        }

        /// <summary>Ghi save ngay, dùng khi túi đồ đổi mà nhật ký nhiệm vụ không đổi.</summary>
        public void Save()
        {
            if (useSave) ServiceLocator.Get<IDataStorageService>()?.Save(Constants.QUEST_KEY, Log.Data, StorageType.PlayerPrefs);
        }
        #endregion
    }
}
