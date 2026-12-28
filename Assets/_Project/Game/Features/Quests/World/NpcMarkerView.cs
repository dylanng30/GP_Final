using TMPro;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Biểu tượng !, ?, ◆ và tên trên đầu NPC, luôn quay về camera. ◆ là hình khối vì font HUD không có ký tự này.</summary>
    public sealed class NpcMarkerView : MonoBehaviour
    {
        private static readonly Color MainColor = new Color(1f, 0.78f, 0.2f);
        private static readonly Color SideColor = new Color(0.45f, 0.8f, 1f);

        private const float BobHeight = 0.08f;
        private const float BobSpeed = 3f;
        // Gần hơn mức này thì chữ choán hết màn hình.
        private const float HideLabelDistance = 3.5f;

        [SerializeField] private Transform iconAnchor;
        [SerializeField] private TMP_Text symbol;
        [SerializeField] private Renderer diamond;
        [SerializeField] private Transform nameLabel;

        private Vector3 _anchorPosition;
        private MaterialPropertyBlock _block;

        private void Awake()
        {
            _anchorPosition = iconAnchor.localPosition;
        }

        public void Show(NpcMarker marker, bool isMain)
        {
            Color color = isMain ? MainColor : SideColor;

            symbol.gameObject.SetActive(marker == NpcMarker.Offer || marker == NpcMarker.TurnIn);
            symbol.text = marker == NpcMarker.TurnIn ? "?" : "!";
            symbol.color = color;

            diamond.gameObject.SetActive(marker == NpcMarker.Talk);
            _block ??= new MaterialPropertyBlock();
            _block.SetColor("_BaseColor", color);
            diamond.SetPropertyBlock(_block);
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view == null) return;

            iconAnchor.localPosition = _anchorPosition + Vector3.up * (Mathf.Sin(Time.time * BobSpeed) * BobHeight);
            iconAnchor.rotation = view.transform.rotation;
            nameLabel.rotation = view.transform.rotation;

            bool isLabelVisible = Vector3.Distance(view.transform.position, nameLabel.position) > HideLabelDistance;
            if (nameLabel.gameObject.activeSelf != isLabelVisible) nameLabel.gameObject.SetActive(isLabelVisible);
        }
    }
}
