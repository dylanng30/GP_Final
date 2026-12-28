using System.Collections.Generic;
using Dylanng;
using Game.Combat;
using Game.Events;
using Game.Gameplay.Controllers;
using Game.Gameplay.Entities;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Quests
{
    /// <summary>
    /// Tìm đường tới mục tiêu của nhiệm vụ đang theo dõi và cho hero tự chạy theo đường đó.
    /// Hero chạy bằng input di chuyển như khi kéo joystick, nên animation, đồng đội và combat không cần biết gì thêm.
    /// </summary>
    public sealed class QuestNavigator : MonoBehaviour
    {
        private const float RepathInterval = 0.4f;
        private const float CornerReachedDistance = 0.6f;
        private const float HeroSampleRadius = 4f;
        private const float TargetSampleRadius = 8f;

        private const float StuckCheckInterval = 1f;
        private const float StuckMoveDistance = 0.6f;
        private const int MaxStuckChecks = 4;

        private readonly List<Vector3> _path = new List<Vector3>();
        private NavMeshPath _navPath;
        private QuestManager _quests;
        private QuestSO _selected;
        private QuestTarget _target;
        private bool _hasTarget;
        private float _repathTimer;

        private Vector3 _stuckCheckPosition;
        private float _stuckTimer;
        private int _stuckCount;

        public bool IsRunning { get; private set; }

        /// <summary>Đường từ hero tới mục tiêu, điểm đầu là hero. Rỗng nếu nhiệm vụ không có nơi cần tới.</summary>
        public IReadOnlyList<Vector3> Path => _path;

        /// <summary>Nhiệm vụ người chơi chọn gần nhất, mặc định là nhiệm vụ chính.</summary>
        public QuestSO Tracked => _selected != null && _quests.Log.IsRunning(_selected) ? _selected : _quests.Log.CurrentMainQuest;

        private void Awake()
        {
            _quests = GetComponent<QuestManager>();
            _navPath = new NavMeshPath();
        }

        private void OnDisable() => Stop();

        public bool TryGetTarget(out QuestTarget target)
        {
            target = _target;
            return _hasTarget;
        }

        /// <summary>Bấm thẻ nhiệm vụ: chạy tới mục tiêu, bấm lại thẻ đang chạy thì dừng.</summary>
        public void Toggle(QuestSO quest)
        {
            if (IsRunning && Tracked == quest)
            {
                Stop();
                return;
            }

            _selected = quest;
            Repath();
            if (!_hasTarget)
            {
                EventBus.Publish(new QuestToastEvent(quest.Title, "Mục tiêu này không có nơi cần tới"));
                return;
            }

            QuestGate gate = QuestTargetResolver.FindBlockingGate(_target.Position);
            if (gate != null)
            {
                gate.Announce();
                return;
            }

            IsRunning = true;
            ResetStuckCheck();
            SetCameraFollow(true);
        }

        public void Stop()
        {
            if (!IsRunning) return;

            IsRunning = false;
            ServiceLocator.Get<InputManager>()?.SetAutoMovement(Vector2.zero);
            SetCameraFollow(false);
        }

        private void Update()
        {
            HeroInstance hero = _quests.Party.GetActiveHero();
            if (hero == null) return;

            _repathTimer -= Time.deltaTime;
            if (_repathTimer <= 0f) Repath();

            if (IsRunning) Run(hero);
        }

        private void Repath()
        {
            _repathTimer = RepathInterval;
            _path.Clear();

            HeroInstance hero = _quests.Party.GetActiveHero();
            QuestSO quest = Tracked;
            _hasTarget = hero != null && quest != null
                                      && QuestTargetResolver.TryResolve(_quests, quest, hero.transform.position, out _target);
            if (!_hasTarget) return;

            Vector3 from = hero.transform.position;
            if (NavMesh.SamplePosition(from, out NavMeshHit start, HeroSampleRadius, NavMesh.AllAreas)
                && NavMesh.SamplePosition(_target.Position, out NavMeshHit end, TargetSampleRadius, NavMesh.AllAreas)
                && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, _navPath)
                && _navPath.status != NavMeshPathStatus.PathInvalid)
            {
                _path.AddRange(_navPath.corners);
                return;
            }

            // Hero đang ở chỗ không có NavMesh (vừa nhảy lên mái, đá) thì chỉ thẳng hướng.
            _path.Add(from);
            _path.Add(_target.Position);
        }

        private void Run(HeroInstance hero)
        {
            var input = ServiceLocator.Get<InputManager>();
            bool isInterrupted = input.IsMovingManually || input.AttackInput || _quests.Dialogue.IsOpen || hero.IsDead;
            if (isInterrupted || !_hasTarget)
            {
                Stop();
                return;
            }

            Vector3 position = hero.transform.position;
            if (FlatDistance(position, _target.Position) <= _target.StopDistance)
            {
                // Tới nơi có thể làm nhiệm vụ sang bước mới (chạm điểm sáng, vào khu vực), nên hỏi lại đích trước khi dừng.
                Repath();
                if (!_hasTarget || FlatDistance(position, _target.Position) <= _target.StopDistance)
                {
                    Stop();
                    return;
                }
            }

            while (_path.Count > 1 && FlatDistance(position, _path[0]) <= CornerReachedDistance) _path.RemoveAt(0);
            if (FlatDistance(position, _path[0]) <= CornerReachedDistance)
            {
                // Hết đường mà chưa tới: mục tiêu nằm ngoài vùng đi được.
                Stop();
                return;
            }

            input.SetAutoMovement(CharacterMotor.ToViewInput(_path[0] - position));
            CheckStuck(hero);
        }

        /// <summary>NavMesh không biết quái và đồng đội, nên có thể bị chặn. Thử nhảy qua trước khi bỏ cuộc.</summary>
        private void CheckStuck(HeroInstance hero)
        {
            _stuckTimer += Time.deltaTime;
            if (_stuckTimer < StuckCheckInterval) return;

            bool hasMoved = Vector3.Distance(hero.transform.position, _stuckCheckPosition) >= StuckMoveDistance;
            int count = hasMoved || hero.IsCasting ? 0 : _stuckCount + 1;
            ResetStuckCheck();
            _stuckCount = count;
            if (count == 0) return;

            if (count >= MaxStuckChecks)
            {
                Stop();
                EventBus.Publish(new QuestToastEvent("Đã dừng tự chạy", "Đường bị chặn, hãy tự đi tiếp"));
                return;
            }
            hero.Jump();
        }

        private void ResetStuckCheck()
        {
            _stuckTimer = 0f;
            _stuckCount = 0;
            HeroInstance hero = _quests.Party.GetActiveHero();
            if (hero != null) _stuckCheckPosition = hero.transform.position;
        }

        private static void SetCameraFollow(bool isFollowing)
        {
            if (CameraController.Instance != null) CameraController.Instance.FollowsHeading = isFollowing;
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}
