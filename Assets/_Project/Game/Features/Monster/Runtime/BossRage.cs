using System;
using System.Collections;
using System.Collections.Generic;
using Game.Audio;
using Game.Combat;
using Game.Combat.Abilities;
using Game.Combat.Abilities.Effects;
using Game.Combat.Domain;
using Game.Combat.Feedback;
using Game.Gameplay.AI.Controllers;
using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Monster
{
    public enum BossMood
    {
        Calm,
        Angry,
        Enraged
    }

    /// <summary>
    /// Tâm trạng của boss thể hiện trên model: bình thường khi chưa có ai, giận khi vào giao tranh,
    /// cuồng nộ ở pha 2. Mỗi mức có lớp phủ phát sáng trên da, VFX gắn vào xương và dáng đứng riêng.
    /// Vào pha 2 thì boss gầm (bất tử trong lúc gầm), nhận trạng thái tăng chỉ số và đổi sang bộ skill cuồng nộ.
    /// </summary>
    [RequireComponent(typeof(BossBotController), typeof(HeroInstance))]
    public sealed class BossRage : MonoBehaviour
    {
        [Serializable]
        public sealed class Attachment
        {
            public GameObject Prefab;
            public string Bone = "head.x";
            [Tooltip("Tính theo trục của xương, đơn vị mét trong thế giới")]
            public Vector3 Offset;
            public float Scale = 1f;
            [Tooltip("Hiện từ mức này")]
            public BossMood From = BossMood.Angry;
            [Tooltip("Ẩn khi vượt quá mức này, ví dụ mắt thường nhường chỗ cho mắt cuồng nộ")]
            public BossMood To = BossMood.Enraged;
            [Tooltip("Luôn hướng lên trời dù xương xoay, dùng cho lửa và khói")]
            public bool Upright = true;
        }

        private sealed class LiveAttachment
        {
            public Attachment Source;
            public Transform Instance;
            public Quaternion BaseRotation;
        }

        /// <summary>Xoay cộng thêm lên xương sau khi Animator chạy. Nhớ kết quả cũ để không cộng dồn khi Animator bị cull.</summary>
        private sealed class PosedBone
        {
            public Transform Bone;
            private Quaternion _base;
            private Quaternion _applied;
            private bool _hasApplied;

            public void Rotate(Quaternion worldRotation)
            {
                _base = _hasApplied && Bone.localRotation == _applied ? _base : Bone.localRotation;
                Bone.localRotation = _base;
                Bone.rotation = worldRotation * Bone.rotation;
                _applied = Bone.localRotation;
                _hasApplied = true;
            }
        }

        private static readonly int RageId = Shader.PropertyToID("_Rage");
        private static readonly int PulseSpeedId = Shader.PropertyToID("_PulseSpeed");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        [Header("--- Lớp phủ trên da ---")]
        [SerializeField] private Material overlayMaterial;
        [SerializeField, Range(0f, 1f)] private float angryIntensity = 0.35f;
        [SerializeField, Range(0f, 1f)] private float enragedIntensity = 0.85f;
        [SerializeField] private float moodBlendSpeed = 1.6f;

        [Header("--- VFX gắn trên model ---")]
        [SerializeField] private List<Attachment> attachments = new List<Attachment>();
        [SerializeField] private float fadeDuration = 0.8f;

        [Header("--- Dáng đứng ---")]
        [SerializeField] private string headBone = "head.x";
        [SerializeField] private string spineBone = "spine_02.x";
        [SerializeField] private string leftArmBone = "arm_stretch.l";
        [SerializeField] private string rightArmBone = "arm_stretch.r";
        [Tooltip("Cúi người ra trước khi giận, khi cuồng nộ (độ)")]
        [SerializeField] private Vector2 hunch = new Vector2(6f, 11f);
        [Tooltip("Biên độ thở khi giận, khi cuồng nộ (độ)")]
        [SerializeField] private Vector2 breathing = new Vector2(2f, 4.5f);
        [SerializeField] private Vector2 breathsPerSecond = new Vector2(0.7f, 1.5f);

        [Header("--- Gầm ---")]
        [Tooltip("Lần đầu thấy kẻ địch: gầm ngắn. Nghỉ đủ lâu mới gầm lại")]
        [SerializeField] private float alertRoarDuration = 1f;
        [SerializeField] private float alertRoarCooldown = 15f;
        [SerializeField] private float enrageRoarDuration = 1.9f;
        [SerializeField] private string roarSoundKey = "boss_roar";
        [Tooltip("Trạng thái giữ boss đứng yên và bất tử trong lúc gầm vào pha 2")]
        [SerializeField] private StatusDefinitionSO roarStatus;
        [Tooltip("CastEffects chạy lúc lấy hơi, Effects chạy lúc gầm bung ra")]
        [SerializeField] private AbilitySO enrageRoar;

        [Header("--- Pha 2 ---")]
        [SerializeField] private StatusDefinitionSO rageStatus;
        [Tooltip("Skill thay theo slot khi cuồng nộ")]
        [SerializeField] private List<AbilitySO> rageAbilities = new List<AbilitySO>();

        // Phần đầu của tiếng gầm là lấy hơi, sau mốc này thì bung ra.
        private const float RoarBurst = 0.32f;
        private const float EndlessDuration = 99999f;
        private const float MaxWaitForAction = 4f;

        private readonly List<LiveAttachment> _live = new List<LiveAttachment>();
        private BossBotController _bot;
        private HeroInstance _actor;
        private Material _overlay;
        private PosedBone _head;
        private PosedBone _spine;
        private PosedBone _leftArm;
        private PosedBone _rightArm;
        private Coroutine _roarRoutine;
        private BossMood _mood;
        private bool _isEnraged;
        private float _intensity;
        private float _hunchBlend;
        private float _breathPhase;
        private float _roarTime = -1f;
        private float _roarDuration;
        private float _nextAlertRoar;

        public BossMood Mood => _mood;

        private void Awake()
        {
            _bot = GetComponent<BossBotController>();
            _actor = GetComponent<HeroInstance>();
        }

        private void Start()
        {
            AddOverlay();
            _head = FindBone(headBone);
            _spine = FindBone(spineBone);
            _leftArm = FindBone(leftArmBone);
            _rightArm = FindBone(rightArmBone);
        }

        private void OnEnable()
        {
            _bot.PhaseChanged += OnPhaseChanged;
            _bot.TargetAcquired += OnTargetAcquired;
        }

        private void OnDisable()
        {
            _bot.PhaseChanged -= OnPhaseChanged;
            _bot.TargetAcquired -= OnTargetAcquired;
        }

        private void OnDestroy()
        {
            if (_overlay != null) Destroy(_overlay);
        }

        #region --- Chuyển mức ---

        private void OnTargetAcquired()
        {
            if (_isEnraged || _actor.IsDead || Time.time < _nextAlertRoar) return;

            _nextAlertRoar = Time.time + alertRoarCooldown;
            // Tiếng gầm lúc phát hiện kẻ địch do MonsterInstance phát.
            StartRoarPose(alertRoarDuration);
        }

        private void OnPhaseChanged(bool isPhase2)
        {
            if (_roarRoutine != null) StopCoroutine(_roarRoutine);
            _roarRoutine = null;

            if (isPhase2)
            {
                _roarRoutine = StartCoroutine(Enrage());
                return;
            }

            _isEnraged = false;
            _roarTime = -1f;
            _actor.SetAbilityOverrides(null);
            if (rageStatus != null) _actor.Status.Set.Remove(rageStatus);
        }

        private IEnumerator Enrage()
        {
            // Đang nhảy hoặc đang vung tay thì xong đòn đã, không gầm giữa không trung.
            float waited = 0f;
            while ((_actor.IsCasting || !_actor.Status.CanAct) && waited < MaxWaitForAction)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (_actor.IsDead) yield break;

            if (roarStatus != null) _actor.Status.Set.Apply(roarStatus, enrageRoarDuration, 0f, gameObject);
            _actor.StopMove();
            var context = new AbilityContext(gameObject, null, transform.position, _actor.Element, enrageRoar);
            if (enrageRoar != null) enrageRoar.ExecuteCastEffects(context);
            StartRoarPose(enrageRoarDuration);

            yield return new WaitForSeconds(enrageRoarDuration * RoarBurst);
            if (_actor.IsDead) yield break;

            _isEnraged = true;
            GameSound.Play(roarSoundKey, transform.position);
            if (enrageRoar != null) enrageRoar.ExecuteEffects(context);
            if (rageStatus != null) _actor.Status.Set.Apply(rageStatus, EndlessDuration, 0f, gameObject);
            _actor.SetAbilityOverrides(rageAbilities);
            _roarRoutine = null;
        }

        private void StartRoarPose(float duration)
        {
            _roarTime = 0f;
            _roarDuration = Mathf.Max(0.1f, duration);
        }

        private BossMood ResolveMood()
        {
            if (_actor.IsDead) return BossMood.Calm;
            if (_isEnraged) return BossMood.Enraged;
            return _bot.CurrentTarget != null ? BossMood.Angry : BossMood.Calm;
        }

        #endregion

        private void Update()
        {
            BossMood mood = ResolveMood();
            if (mood != _mood)
            {
                _mood = mood;
                RefreshAttachments();
            }

            float target = mood == BossMood.Enraged ? enragedIntensity : mood == BossMood.Angry ? angryIntensity : 0f;
            _intensity = Mathf.MoveTowards(_intensity, target, Time.deltaTime * moodBlendSpeed);
            _hunchBlend = Mathf.MoveTowards(_hunchBlend, (float)mood, Time.deltaTime * 2f);
            _breathPhase += Time.deltaTime * Mathf.PI * 2f * ByMood(breathsPerSecond);
            if (_overlay != null)
            {
                _overlay.SetFloat(RageId, Mathf.Clamp01(_intensity + RoarWeight() * 0.35f));
                _overlay.SetFloat(PulseSpeedId, Mathf.PI * 2f * Mathf.Max(0.3f, ByMood(breathsPerSecond)));
            }

            if (_roarTime < 0f) return;

            _roarTime += Time.deltaTime;
            if (_roarTime >= _roarDuration || _actor.IsDead) _roarTime = -1f;
        }

        #region --- Dáng đứng ---

        private void LateUpdate()
        {
            if (!_actor.IsDead && (_hunchBlend > 0f || _roarTime >= 0f)) Pose();

            foreach (LiveAttachment live in _live)
            {
                if (live.Instance != null && live.Source.Upright) live.Instance.rotation = transform.rotation * live.BaseRotation;
            }
        }

        private void Pose()
        {
            // Lúc ra đòn thì nhường cho animation, chỉ giữ một phần để dáng không bị cứng.
            bool isActing = _actor.IsCasting || _actor.IsBasicAttacking || !_actor.Status.CanAct;
            float idle = (isActing && _roarTime < 0f ? 0.35f : 1f) * (_roarTime >= 0f ? 1f - RoarWeight() : 1f);
            float breath = Mathf.Sin(_breathPhase) * ByMood(breathing) * idle;
            float lean = ByMood(hunch) * idle;

            float crouch = 0f;
            float roar = 0f;
            if (_roarTime >= 0f)
            {
                float t = _roarTime / _roarDuration;
                crouch = Mathf.Sin(Mathf.Clamp01(t / RoarBurst) * Mathf.PI);
                roar = RoarWeight();
            }
            float shake = roar * (Mathf.PerlinNoise(Time.time * 22f, 0.3f) - 0.5f) * 14f;

            Vector3 right = transform.right;
            Vector3 forward = transform.forward;
            _spine?.Rotate(Quaternion.AngleAxis(lean + breath + crouch * 20f - roar * 24f, right));
            _head?.Rotate(Quaternion.AngleAxis(-lean * 0.6f - breath * 0.5f + crouch * 14f - roar * 26f, right) * Quaternion.AngleAxis(shake, transform.up));
            _leftArm?.Rotate(Quaternion.AngleAxis(-roar * 34f - breath * 0.6f, forward) * Quaternion.AngleAxis(roar * 22f - crouch * 18f, right));
            _rightArm?.Rotate(Quaternion.AngleAxis(roar * 34f + breath * 0.6f, forward) * Quaternion.AngleAxis(roar * 22f - crouch * 18f, right));
        }

        /// <summary>0 lúc lấy hơi, bật lên 1 khi gầm bung ra, giảm dần ở phần cuối.</summary>
        private float RoarWeight()
        {
            if (_roarTime < 0f) return 0f;

            float t = _roarTime / _roarDuration;
            return Mathf.SmoothStep(0f, 1f, (t - RoarBurst) / 0.1f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.8f) / 0.2f));
        }

        /// <summary>Trộn theo mức: 0 khi bình thường, x khi giận, y khi cuồng nộ.</summary>
        private float ByMood(Vector2 values)
        {
            return _hunchBlend <= 1f ? values.x * _hunchBlend : Mathf.Lerp(values.x, values.y, _hunchBlend - 1f);
        }

        private PosedBone FindBone(string boneName)
        {
            Transform bone = _actor.GetBone(boneName);
            return bone != null ? new PosedBone { Bone = bone } : null;
        }

        #endregion

        #region --- Lớp phủ, VFX ---

        /// <summary>
        /// Thêm material phủ một lần rồi chỉ đổi _Rage. Không gắn gỡ theo mức vì lúc đổi pha thường trùng lúc
        /// HitReaction đang thay material để chớp trắng.
        /// </summary>
        private void AddOverlay()
        {
            if (overlayMaterial == null) return;

            foreach (Renderer candidate in GetComponentsInChildren<Renderer>(false))
            {
                if (!HitReaction.IsCharacterRenderer(candidate)) continue;

                if (_overlay == null)
                {
                    _overlay = new Material(overlayMaterial) { name = "BossRageOverlay" };
                    Material skin = candidate.sharedMaterial;
                    if (skin != null && skin.HasProperty(BaseMapId)) _overlay.SetTexture(BaseMapId, skin.GetTexture(BaseMapId));
                }
                candidate.sharedMaterials = new List<Material>(candidate.sharedMaterials) { _overlay }.ToArray();
            }
        }

        private void RefreshAttachments()
        {
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                if (IsShown(_live[i].Source)) continue;

                FadeOut(_live[i].Instance);
                _live.RemoveAt(i);
            }

            foreach (Attachment attachment in attachments)
            {
                if (IsShown(attachment) && !_live.Exists(live => live.Source == attachment)) Attach(attachment);
            }
        }

        private bool IsShown(Attachment attachment) => _mood != BossMood.Calm && _mood >= attachment.From && _mood <= attachment.To;

        private void Attach(Attachment attachment)
        {
            if (attachment.Prefab == null) return;

            Transform bone = string.IsNullOrEmpty(attachment.Bone) ? transform : _actor.GetBone(attachment.Bone);
            if (bone == null) return;

            Vector3 position = bone.position + bone.rotation * attachment.Offset;
            Quaternion baseRotation = attachment.Prefab.transform.rotation;
            GameObject vfx = VfxSpawner.Spawn(attachment.Prefab, position,
                attachment.Upright ? transform.rotation * baseRotation : bone.rotation * baseRotation, bone);

            // Xương của model có tỉ lệ riêng, chia lại để Scale là kích thước thật.
            vfx.transform.localScale = attachment.Prefab.transform.localScale * (attachment.Scale / Mathf.Max(0.001f, bone.lossyScale.x / transform.lossyScale.x));
            VfxSpawner.MuteBuiltInAudio(vfx);
            _live.Add(new LiveAttachment { Source = attachment, Instance = vfx.transform, BaseRotation = baseRotation });
        }

        private void FadeOut(Transform instance)
        {
            if (instance == null) return;

            foreach (ParticleSystem particles in instance.GetComponentsInChildren<ParticleSystem>())
            {
                particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
            foreach (TrailRenderer trail in instance.GetComponentsInChildren<TrailRenderer>()) trail.emitting = false;
            Destroy(instance.gameObject, fadeDuration);
        }

        #endregion
    }
}
