using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens.Hero
{
    /// <summary>Tên, cấp, hệ và vai trò của một hero.</summary>
    public class HeroNamePlate : MonoBehaviour
    {
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private Image elementIcon;
        [SerializeField] private TMP_Text elementText;
        [SerializeField] private Image roleIcon;
        [SerializeField] private TMP_Text roleText;

        public void Bind(HeroProfile hero)
        {
            nameText.text = hero.Name;
            levelText.text = $"Cấp {hero.Level}";
            elementIcon.sprite = hero.Element.Emblem;
            elementText.text = hero.Element.DisplayName;
            roleIcon.sprite = hero.Role.Icon;
            roleText.text = hero.Role.DisplayName;
        }
    }
}
