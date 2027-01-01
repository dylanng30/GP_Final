using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>Xoay đều quanh một trục, dùng cho dòng nước xoáy quanh khiên.</summary>
    public sealed class Spin : MonoBehaviour
    {
        [SerializeField] private Vector3 degreesPerSecond = new Vector3(0f, 180f, 0f);

        private void Update() => transform.Rotate(degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
