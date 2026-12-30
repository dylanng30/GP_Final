using System.Collections;
using DG.Tweening;
using Dylanng;
using Game.Combat.Abilities.Events;
using Game.Combat.Stats;
using Game.Gameplay.AI.Controllers;
using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Monster
{
    /// <summary>
    /// Vòng đời của một con quái thường: chỉ số khởi tạo, hồi đầy máu khi bỏ đuổi về lại điểm spawn,
    /// ngã xuống (bằng clip chết hoặc lật model bằng code) rồi lún xuống đất khi chết,
    /// và tái xuất hiện ở điểm spawn sau một khoảng thời gian.
    /// AI đuổi đánh và giới hạn vùng hoạt động nằm ở EnemyBotController.
    /// </summary>
    [RequireComponent(typeof(HeroInstance))]
    public class MonsterInstance : MonoBehaviour
    {
        // Clip chết của boss ngã xong ở khoảng 75%, phần còn lại nằm yên.
        private const float DeathFallPortion = 0.75f;

        // Xác rơi: dò đất từ trên thân xuống.
        private const float CorpseGravity = 20f;
        private const float GroundProbeHeight = 1f;
        private const float GroundProbeDistance = 30f;
        private static readonly RaycastHit[] GroundHits = new RaycastHit[8];

        [Tooltip("Tên hiện trên thanh máu mục tiêu")]
        [SerializeField] private string displayName;

        [Tooltip("Loại quái dùng cho nhiệm vụ, ví dụ E_CRAB, B001")]
        [SerializeField] private string enemyId;

        [Header("--- STATS ---")]
        [SerializeField] private float maxHp = 1500f;
        [SerializeField] private float attack = 80f;
        [SerializeField] private float defense = 40f;
        [SerializeField] private float critRate = 0.05f;
        [SerializeField] private float critDamage = 1.5f;

        [Header("--- RESET ---")]
        [Tooltip("Hồi đầy máu khi đã mất mục tiêu và về tới gần điểm spawn")]
        [SerializeField] private bool healOnReturn = true;
        [SerializeField] private float returnedDistance = 1.2f;

        [Header("--- DEATH & RESPAWN ---")]
        [Tooltip("Phần hình ảnh để lật và lún khi chết. Để trống sẽ dùng con đầu tiên")]
        [SerializeField] private Transform visualRoot;
        [Tooltip("Độ dài clip Death (giây) cho model có animation chết riêng. 0 = không có clip, lật model bằng code")]
        [SerializeField] private float deathClipDuration;
        [SerializeField] private float flipDuration = 0.35f;
        [Tooltip("Góc xoay model khi chết. (0,0,175): lật ngửa như cua, rùa. (-88,0,0): ngã ngửa ra sau cho quái đứng thẳng")]
        [SerializeField] private Vector3 deathRotation = new Vector3(0f, 0f, 175f);
        [Tooltip("Nâng model lên khi lật ngửa để thân không chìm xuống đất (pivot ở chân). Gần bằng chiều cao model. Model có clip chết: độ cao xác so với lúc sống, âm để quái bay rơi chạm đất")]
        [SerializeField] private float flipLift = 1.15f;
        [SerializeField] private float corpseDuration = 1.5f;
        [SerializeField] private float sinkDuration = 0.8f;
        [SerializeField] private float sinkDepth = 1.6f;
        [Tooltip("Số giây sau khi chết thì quái xuất hiện lại. 0 = không hồi sinh")]
        [SerializeField] private float respawnDelay = 10f;
        [SerializeField] private float respawnGrowDuration = 0.45f;

        [Header("--- SOUND ---")]
        [SerializeField] private MonsterSounds sounds = new MonsterSounds();

        private float _nextAlertTime;
        private Game.Audio.StrideCounter _stride;
        private HeroInstance _actor;
        private EnemyBotController _bot;
        private CharacterController _body;
        private float _corpseFallSpeed;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private Vector3 _visualPosition;
        private Quaternion _visualRotation;
        private Vector3 _visualScale;
        private bool _isReturning;
        private Coroutine _deathRoutine;

        private bool HasDeathClip => deathClipDuration > 0f;
        private float FallDuration => HasDeathClip ? deathClipDuration : flipDuration;

        public Vector3 SpawnPosition => _spawnPosition;
        public string DisplayName => displayName;
        public string EnemyId => enemyId;
        public MonsterSounds Sounds => sounds;

        /// <summary>Đã chết, xác đã biến mất và không tự hồi sinh.</summary>
        public bool IsGoneForGood { get; private set; }
        public bool IsAlive => !_actor.IsDead;

        private void Awake()
        {
            _actor = GetComponent<HeroInstance>();
            _bot = GetComponent<EnemyBotController>();
            _body = GetComponent<CharacterController>();
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;

            if (visualRoot == null && transform.childCount > 0) visualRoot = transform.GetChild(0);
            if (visualRoot != null)
            {
                _visualPosition = visualRoot.localPosition;
                _visualRotation = visualRoot.localRotation;
                _visualScale = visualRoot.localScale;
            }

            // Khởi tạo trước Start của HeroInstance để nó không dùng chỉ số mặc định.
            var stats = GetComponent<StatController>();
            if (stats == null) return;

            stats.InitializeStat(StatType.MaxHP, maxHp);
            stats.InitializeStat(StatType.ATK, attack);
            stats.InitializeStat(StatType.DEF, defense);
            stats.InitializeStat(StatType.CritRate, critRate);
            stats.InitializeStat(StatType.CritDamage, critDamage);
        }

        private void OnEnable()
        {
            _actor.Health.Died += OnDied;
            EventBus.Subscribe<DamageDealtEvent>(OnDamageDealt);
            EventBus.Subscribe<MeleeAttackStartedEvent>(OnMeleeAttackStarted);
            if (_bot != null) _bot.TargetAcquired += OnTargetAcquired;
        }

        private void OnDisable()
        {
            _actor.Health.Died -= OnDied;
            EventBus.Unsubscribe<DamageDealtEvent>(OnDamageDealt);
            EventBus.Unsubscribe<MeleeAttackStartedEvent>(OnMeleeAttackStarted);
            if (_bot != null) _bot.TargetAcquired -= OnTargetAcquired;
            if (visualRoot != null) visualRoot.DOKill();
        }

        private void PlaySound(string key) => Game.Audio.GameSound.Play(key, transform.position);

        private void OnTargetAcquired()
        {
            // Mục tiêu ra vào tầm liên tục thì không kêu lại ngay.
            if (Time.time < _nextAlertTime) return;

            _nextAlertTime = Time.time + sounds.AlertCooldown;
            PlaySound(sounds.AlertKey);
        }

        private void OnMeleeAttackStarted(MeleeAttackStartedEvent evt)
        {
            if (evt.Attacker == gameObject) PlaySound(sounds.AttackKey);
        }

        private void UpdateFootsteps()
        {
            if (string.IsNullOrEmpty(sounds.StepKey)) return;

            bool isWalking = _actor.IsGrounded && _actor.Status.CanMove && _actor.CurrentMoveInput.sqrMagnitude > 0.01f;
            if (_stride.Tick(transform.position, isWalking, sounds.StepDistance)) PlaySound(sounds.StepKey);
        }

        /// <summary>Bị đánh từ ngoài tầm phát hiện thì vẫn quay sang đuổi kẻ tấn công.</summary>
        private void OnDamageDealt(DamageDealtEvent evt)
        {
            if (evt.Target == gameObject && !evt.IsPeriodic && !_actor.IsDead) PlaySound(sounds.HurtKey);
            if (evt.Target != gameObject || evt.Caster == null || _bot == null || !_bot.enabled) return;
            if (_actor.IsDead || _bot.CurrentTarget != null) return;

            ITargetable attacker = evt.Caster.GetComponentInParent<ITargetable>();
            if (attacker != null && attacker != (ITargetable)_actor) _bot.TrySetTarget(attacker);
        }

        private void Update()
        {
            if (_actor.IsDead)
            {
                UpdateCorpse();
                return;
            }

            UpdateFootsteps();
            if (!healOnReturn || _bot == null) return;

            if (_bot.CurrentTarget != null)
            {
                _isReturning = false;
                return;
            }

            if (_actor.Health.Ratio < 1f && _bot.DistanceToSpawn > returnedDistance) _isReturning = true;

            if (_isReturning && _bot.DistanceToSpawn <= returnedDistance)
            {
                _isReturning = false;
                _actor.Health.Restore(_actor.Health.Max);
            }
        }

        /// <summary>
        /// Xác không chặn đường: tắt collider suốt lúc chết. Kiểm tra mỗi frame vì cú nhảy của boss tự bật lại
        /// CharacterController khi đáp. Collider tắt thì motor ngừng kéo xuống, nên xác đang ở trên không tự rơi ở đây.
        /// </summary>
        private void UpdateCorpse()
        {
            if (_body == null) return;
            if (_body.enabled) _body.enabled = false;

            Vector3 position = transform.position;
            if (!TryFindGround(position, out float ground)) return;

            float restHeight = ground + _body.skinWidth;
            if (position.y <= restHeight)
            {
                _corpseFallSpeed = 0f;
                if (position.y >= ground) return;

                position.y = ground;
            }
            else
            {
                _corpseFallSpeed += CorpseGravity * Time.deltaTime;
                position.y = Mathf.Max(restHeight, position.y - _corpseFallSpeed * Time.deltaTime);
            }
            transform.position = position;
        }

        /// <summary>Mặt đất gần nhất bên dưới, bỏ qua mọi nhân vật.</summary>
        private static bool TryFindGround(Vector3 position, out float height)
        {
            height = 0f;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * GroundProbeHeight, Vector3.down, GroundHits,
                GroundProbeDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = GroundHits[i];
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<ITargetable>() != null) continue;

                nearest = hit.distance;
                height = hit.point.y;
            }
            return nearest < float.MaxValue;
        }

        private void OnDied()
        {
            _corpseFallSpeed = 0f;
            if (_deathRoutine != null) StopCoroutine(_deathRoutine);
            _deathRoutine = StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            if (_bot != null)
            {
                _bot.ClearTarget();
                _bot.enabled = false;
            }
            _isReturning = false;

            if (visualRoot != null) visualRoot.DOKill();
            if (visualRoot != null && HasDeathClip)
            {
                visualRoot.DOLocalMoveY(_visualPosition.y + flipLift, deathClipDuration * DeathFallPortion).SetEase(Ease.InQuad);
            }
            else if (visualRoot != null)
            {
                Sequence flip = DOTween.Sequence().SetLink(visualRoot.gameObject);
                flip.Append(visualRoot.DOLocalJump(_visualPosition + Vector3.up * flipLift, 0.5f, 1, flipDuration));
                flip.Join(visualRoot.DOLocalRotateQuaternion(_visualRotation * Quaternion.Euler(deathRotation), flipDuration).SetEase(Ease.OutQuad));
            }

            yield return new WaitForSeconds(FallDuration + corpseDuration);

            if (visualRoot != null)
            {
                visualRoot.DOLocalMoveY(_visualPosition.y + flipLift - sinkDepth, sinkDuration).SetEase(Ease.InQuad);
                visualRoot.DOScale(_visualScale * 0.6f, sinkDuration).SetEase(Ease.InQuad);
            }

            yield return new WaitForSeconds(sinkDuration);

            if (visualRoot != null) visualRoot.gameObject.SetActive(false);
            if (respawnDelay <= 0f)
            {
                IsGoneForGood = true;
                yield break;
            }

            yield return new WaitForSeconds(Mathf.Max(0f, respawnDelay - FallDuration - corpseDuration - sinkDuration));
            Respawn();
        }

        /// <summary>Dựng lại quái không tự hồi sinh, ví dụ boss mà nhiệm vụ cần.</summary>
        public void RespawnNow()
        {
            if (IsGoneForGood) Respawn();
        }

        private void Respawn()
        {
            IsGoneForGood = false;
            _deathRoutine = null;

            if (visualRoot != null)
            {
                visualRoot.DOKill();
                visualRoot.localPosition = _visualPosition;
                visualRoot.localRotation = _visualRotation;
                visualRoot.localScale = _visualScale * 0.05f;
                visualRoot.gameObject.SetActive(true);
            }

            if (_body != null) _body.enabled = true;

            // Bật lại hình ảnh trước để Animator được rebind khi hồi sinh.
            _actor.Revive(_spawnPosition, _spawnRotation);
            if (visualRoot != null) visualRoot.DOScale(_visualScale, respawnGrowDuration).SetEase(Ease.OutBack);

            if (_bot != null) _bot.enabled = true;
            PlaySound(sounds.RespawnKey);
        }
    }
}
