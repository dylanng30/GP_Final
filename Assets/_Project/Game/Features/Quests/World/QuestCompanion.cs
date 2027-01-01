using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>
    /// Bạn đồng hành bay cạnh hero đang điều khiển (Lumi). Tới lượt mình thoại thì bay ra trước, quay mặt về camera và phát clip Talk.
    /// Vị trí tính theo hướng camera chứ không theo hướng hero, để không bị văng qua lại mỗi khi hero quay người.
    /// </summary>
    public sealed class QuestCompanion : MonoBehaviour
    {
        private static readonly int IsTalkingHash = Animator.StringToHash("IsTalking");
        private static readonly int IsFlyingHash = Animator.StringToHash("IsFlying");

        private const float HeroChestHeight = 1.2f;
        private const float ObstacleRadius = 0.3f;

        [Tooltip("Id người nói trong QuestDatabase")]
        [SerializeField] private string speakerId = "LUMI";
        [SerializeField] private Animator animator;

        [Header("Vị trí so với hero (phải, lên, ra xa camera)")]
        [SerializeField] private Vector3 followOffset = new Vector3(1f, 0.2f, 0.2f);
        [SerializeField] private Vector3 talkOffset = new Vector3(0.9f, 0.25f, -0.7f);

        [Header("Chuyển động")]
        [SerializeField] private float followTime = 0.3f;
        [SerializeField] private float turnSpeed = 7f;
        [Tooltip("Bay nhanh hơn mức này thì phát clip Fly")]
        [SerializeField] private float flySpeed = 2.5f;
        [Tooltip("Chậm hơn mức này thì về Idle. Thấp hơn flySpeed để clip không nhấp nháy")]
        [SerializeField] private float hoverSpeed = 1.2f;
        [Tooltip("Cách hero xa hơn mức này (hồi sinh, dịch chuyển) thì hiện ngay cạnh hero")]
        [SerializeField] private float teleportDistance = 12f;

        private Transform _view;
        private Vector3 _velocity;
        private int _obstacleMask;
        private bool _isPlaced;
        private bool _isFlying;

        private void Awake()
        {
            _obstacleMask = ~LayerMask.GetMask("Hero", "Monster", "UI", "Ignore Raycast", "TransparentFX");
            animator.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            QuestManager quests = QuestManager.Current;
            HeroInstance hero = quests != null && quests.Party != null ? quests.Party.GetActiveHero() : null;
            if (hero == null || !TryFindView()) return;

            bool isTalking = quests.Dialogue.SpeakerId == speakerId;
            Move(hero.transform.position, isTalking);
            Turn(hero.transform, isTalking);

            animator.SetBool(IsTalkingHash, isTalking);
            animator.SetBool(IsFlyingHash, _isFlying && !isTalking);
        }

        private bool TryFindView()
        {
            if (_view == null && Camera.main != null) _view = Camera.main.transform;
            return _view != null;
        }

        private void Move(Vector3 heroPosition, bool isTalking)
        {
            Vector3 target = GetTargetPosition(heroPosition, isTalking ? talkOffset : followOffset);
            if (!_isPlaced || (transform.position - heroPosition).sqrMagnitude > teleportDistance * teleportDistance)
            {
                _isPlaced = true;
                _velocity = Vector3.zero;
                transform.position = target;
                animator.gameObject.SetActive(true);
            }

            transform.position = Vector3.SmoothDamp(transform.position, target, ref _velocity, followTime);
            _isFlying = _velocity.magnitude > (_isFlying ? hoverSpeed : flySpeed);
        }

        /// <summary>Đứng sát tường thì kéo lại gần hero, để không chui vào nhà hay đá.</summary>
        private Vector3 GetTargetPosition(Vector3 heroPosition, Vector3 offset)
        {
            Vector3 side = Quaternion.Euler(0f, _view.eulerAngles.y, 0f) * new Vector3(offset.x, 0f, offset.z);
            Vector3 chest = heroPosition + Vector3.up * HeroChestHeight;
            if (Physics.SphereCast(chest, ObstacleRadius, side.normalized, out RaycastHit hit, side.magnitude, _obstacleMask, QueryTriggerInteraction.Ignore))
            {
                side = side.normalized * hit.distance;
            }
            return heroPosition + side + Vector3.up * offset.y;
        }

        private void Turn(Transform hero, bool isTalking)
        {
            Vector3 direction = hero.forward;
            if (isTalking) direction = _view.position - transform.position;
            else if (_isFlying) direction = _velocity;

            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
        }
    }
}
