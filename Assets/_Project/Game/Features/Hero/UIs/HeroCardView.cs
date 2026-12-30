using System;
using Game.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens.Hero
{
    /// <summary>Thẻ chân dung hero: ảnh màu khi được chọn, ảnh xám khi không.</summary>
    public class HeroCardView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image image;

        private HeroProfile _hero;
        private Action<string> _onClick;

        private void Awake()
        {
            button.onClick.AddListener(() => _onClick?.Invoke(_hero.HeroId));
            UiClickSound.SetKey(button, SoundKeys.UiClick);
        }

        /// <summary>Truyền null để ẩn thẻ.</summary>
        public void Bind(HeroProfile hero, bool isSelected, Action<string> onClick)
        {
            gameObject.SetActive(hero != null);
            if (hero == null) return;

            _hero = hero;
            _onClick = onClick;
            image.sprite = isSelected ? hero.Element.Card : hero.Element.CardGray;
        }
    }
}
