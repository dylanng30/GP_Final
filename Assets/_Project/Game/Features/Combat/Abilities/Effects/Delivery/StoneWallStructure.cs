using System.Collections.Generic;
using Dylanng;
using Game.Combat.Abilities.Events;
using Game.Combat.Abilities.Projectiles;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// Tường đá: trồi lên, chặn mọi đòn của kẻ địch đi xuyên qua, gần hết giờ thì nứt rồi sập theo clip của model.
    /// Đạn bị chặn bằng trigger. Đòn cận chiến và đòn vùng bị chặn vì CombatResolver hỏi <see cref="TryBlock"/>.
    /// </summary>
    public class StoneWallStructure : MonoBehaviour
    {
        private enum Phase
        {
            Rising,
            Standing,
            Cracking,
            Collapsing,
            Sinking
        }

        private static readonly List<StoneWallStructure> Active = new List<StoneWallStructure>();
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("--- Model ---")]
        [SerializeField] private Transform visual;
        [SerializeField] private Animator animator;
        [SerializeField] private AnimationClip collapseClip;
        [Tooltip("Giây trong clip mà đá bắt đầu đổ")]
        [SerializeField] private float collapseClipStart = 2.75f;
        [Tooltip("Lõi tối giữa các viên đá, sáng lên khi tường nứt")]
        [SerializeField] private Renderer coreRenderer;
        [SerializeField] private Collider solidCollider;

        [Header("--- Kích thước vùng chặn ---")]
        [SerializeField] private float halfWidth = 2.6f;
        [SerializeField] private float height = 2.8f;

        [Header("--- Nhịp ---")]
        [SerializeField] private float riseDuration = 0.28f;
        [Tooltip("Nứt trong chừng này giây cuối trước khi sập")]
        [SerializeField] private float crackDuration = 0.9f;
        [Tooltip("Khe hở giữa các viên đá khi nứt xong")]
        [SerializeField] private float crackSpread = 0.05f;
        [SerializeField] private float sinkDuration = 0.6f;
        [ColorUsage(false, true)] [SerializeField] private Color crackGlow = new Color(0.35f, 2.1f, 2.3f);

        [Header("--- VFX, âm thanh ---")]
        [SerializeField] private GameObject riseVfx;
        [SerializeField] private float riseVfxScale = 1.3f;
        [SerializeField] private GameObject blockVfx;
        [SerializeField] private float blockVfxScale = 0.6f;
        [SerializeField] private GameObject collapseVfx;
        [SerializeField] private float collapseVfxScale = 1.4f;
        [SerializeField] private string collapseSoundKey = "";

        private const float VfxLifetime = 3f;
        private const float BlockFeedbackInterval = 0.12f;

        private readonly List<Transform> _stones = new List<Transform>();
        private readonly List<Vector3> _restPositions = new List<Vector3>();
        private GameObject _owner;
        private PlayableGraph _graph;
        private AnimationClipPlayable _clip;
        private MaterialPropertyBlock _block;
        private Phase _phase;
        private float _phaseTime;
        private float _standDuration;
        private float _shake;
        private float _lastBlockTime;

        public void Initialize(GameObject owner, float lifetime)
        {
            _owner = owner;
            _standDuration = Mathf.Max(0f, lifetime - riseDuration - crackDuration);
            _block = new MaterialPropertyBlock();

            if (animator != null) animator.enabled = false;
            foreach (Transform stone in visual)
            {
                _stones.Add(stone);
                _restPositions.Add(stone.localPosition);
            }

            SetRise(0f);
            SpawnVfx(riseVfx, transform.position, riseVfxScale);
        }

        private void OnEnable() => Active.Add(this);

        private void OnDisable() => Active.Remove(this);

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        /// <summary>
        /// Đòn từ source tới target có đi xuyên một bức tường của phe target không.
        /// Chỉ chặn kẻ địch của người dựng tường, và chỉ khi tường còn đứng.
        /// </summary>
        public static bool TryBlock(GameObject source, Transform target)
        {
            if (source == null || target == null || source.transform == target) return false;

            foreach (StoneWallStructure wall in Active)
            {
                if (!wall.IsStanding || wall.IsFriendly(source) || !wall.Crosses(source.transform.position, target.position, out Vector3 point)) continue;

                wall.OnBlocked(point);
                return true;
            }
            return false;
        }

        private bool IsStanding => _owner != null && _phase != Phase.Collapsing && _phase != Phase.Sinking;

        private bool Crosses(Vector3 from, Vector3 to, out Vector3 point)
        {
            Vector3 localFrom = transform.InverseTransformPoint(from);
            Vector3 localTo = transform.InverseTransformPoint(to);
            point = default;

            // Hai đầu phải nằm hai bên mặt phẳng tường. Kẻ nhảy hoặc đứng cao hơn tường thì đánh qua được.
            if (localFrom.z * localTo.z >= 0f || localFrom.y > height) return false;

            float t = localFrom.z / (localFrom.z - localTo.z);
            Vector3 crossing = Vector3.Lerp(localFrom, localTo, t);
            if (Mathf.Abs(crossing.x) > halfWidth) return false;

            point = transform.TransformPoint(new Vector3(crossing.x, 1f, 0f));
            return true;
        }

        private void Update()
        {
            if (_owner == null && _phase == Phase.Rising) return;

            _phaseTime += Time.deltaTime;
            _shake = Mathf.MoveTowards(_shake, 0f, Time.deltaTime * 0.4f);

            switch (_phase)
            {
                case Phase.Rising:
                    SetRise(EaseOutBack(Mathf.Clamp01(_phaseTime / riseDuration)));
                    if (_phaseTime >= riseDuration) Enter(Phase.Standing);
                    break;
                case Phase.Standing:
                    PoseStones(0f);
                    if (_phaseTime >= _standDuration) Enter(Phase.Cracking);
                    break;
                case Phase.Cracking:
                    UpdateCracking();
                    break;
                case Phase.Collapsing:
                    UpdateCollapsing();
                    break;
                case Phase.Sinking:
                    visual.localPosition = Vector3.down * (_phaseTime / sinkDuration * 1.2f);
                    if (_phaseTime >= sinkDuration) Destroy(gameObject);
                    break;
            }
        }

        private void Enter(Phase phase)
        {
            _phase = phase;
            _phaseTime = 0f;
        }

        private void SetRise(float ratio) => visual.localPosition = Vector3.down * (height * (1f - ratio));

        private void UpdateCracking()
        {
            float t = Mathf.Clamp01(_phaseTime / crackDuration);
            // Nứt theo ba nhịp giật thay vì nở đều, cho giống đá gãy.
            float cracked = Mathf.Ceil(t * 3f) / 3f;
            _shake = Mathf.Max(_shake, 0.015f * cracked);
            PoseStones(cracked);
            SetGlow(cracked);

            if (t >= 1f) Collapse();
        }

        /// <summary>Tách các viên đá khỏi tâm tường để lộ khe nứt, cộng rung.</summary>
        private void PoseStones(float cracked)
        {
            for (int i = 0; i < _stones.Count; i++)
            {
                Vector3 rest = _restPositions[i];
                Vector3 outward = new Vector3(rest.x, rest.y - 0.9f, 0f).normalized;
                float uneven = 0.5f + 0.5f * Mathf.Sin(i * 12.9898f);
                _stones[i].localPosition = rest + outward * (crackSpread * cracked * uneven) + Random.insideUnitSphere * _shake;
            }
        }

        private void SetGlow(float amount)
        {
            if (coreRenderer == null) return;

            _block.SetColor(EmissionColorId, crackGlow * amount);
            coreRenderer.SetPropertyBlock(_block);
        }

        private void Collapse()
        {
            Enter(Phase.Collapsing);
            if (solidCollider != null) solidCollider.enabled = false;
            if (coreRenderer != null) coreRenderer.enabled = false;

            SpawnVfx(collapseVfx, transform.position + Vector3.up * (height * 0.4f), collapseVfxScale);
            if (!string.IsNullOrEmpty(collapseSoundKey)) EventBus.Publish(new PlayAudioEvent(collapseSoundKey, transform.position));

            if (animator == null || collapseClip == null)
            {
                Enter(Phase.Sinking);
                return;
            }

            animator.enabled = true;
            _graph = PlayableGraph.Create("StoneWallCollapse");
            _clip = AnimationClipPlayable.Create(_graph, collapseClip);
            _clip.SetTime(collapseClipStart);
            AnimationPlayableOutput.Create(_graph, "Collapse", animator).SetSourcePlayable(_clip);
            // SetTime đầu tiên bị lần cập nhật đầu của graph tính dồn, đặt hai lần để clip chạy đúng từ mốc này.
            _clip.SetTime(collapseClipStart);
            _graph.Play();
        }

        private void UpdateCollapsing()
        {
            if (_clip.GetTime() < collapseClip.length) return;

            _graph.Stop();
            animator.enabled = false;
            Enter(Phase.Sinking);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsStanding || !other.TryGetComponent<IBlockableProjectile>(out var projectile)) return;
            if (IsFriendly(projectile.Caster)) return;

            OnBlocked(other.transform.position);
            projectile.Block();
        }

        private void OnBlocked(Vector3 point)
        {
            if (Time.time - _lastBlockTime < BlockFeedbackInterval) return;

            _lastBlockTime = Time.time;
            _shake = 0.05f;
            SpawnVfx(blockVfx, point, blockVfxScale);
        }

        private bool IsFriendly(GameObject caster)
        {
            return _owner != null && caster != null && caster.layer == _owner.layer;
        }

        private static void SpawnVfx(GameObject prefab, Vector3 position, float scale)
        {
            if (prefab == null) return;

            GameObject vfx = VfxSpawner.Spawn(prefab, position, prefab.transform.rotation);
            vfx.transform.localScale *= scale;
            VfxSpawner.MuteBuiltInAudio(vfx);
            Destroy(vfx, VfxLifetime);
        }

        private static float EaseOutBack(float t)
        {
            const float overshoot = 1.1f;
            float p = t - 1f;
            return 1f + p * p * ((overshoot + 1f) * p + overshoot);
        }
    }
}
