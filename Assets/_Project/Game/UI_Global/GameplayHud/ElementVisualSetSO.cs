using System;
using System.Collections.Generic;
using Game.Data.Hero;
using UnityEngine;

namespace Game.UIs.Hud
{
    /// <summary>Hình và tên hiển thị của từng hệ, dùng chung cho thẻ hero, nút skill và thanh máu mục tiêu.</summary>
    [CreateAssetMenu(fileName = "ElementVisualSet", menuName = "SO/UI/ElementVisualSet")]
    public class ElementVisualSetSO : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public GameElement Element;
            public string DisplayName;
            public Sprite Icon;
            [Tooltip("Chân dung tạm cho hero của hệ này, dùng tới khi mỗi hero có ảnh riêng")]
            public Sprite Portrait;
            public Sprite EnergyRing;

            [Header("--- MÀN HEROES ---")]
            public Sprite Emblem;
            public Sprite Card;
            public Sprite CardGray;
            public Sprite FullBody;

            [Header("--- KẾT QUẢ TRIỆU HỒI ---")]
            [Tooltip("Chân dung đã có sẵn khung và dải góc")]
            public Sprite GachaCard;
        }

        [Serializable]
        public class RoleEntry
        {
            public HeroRole Role;
            public string DisplayName;
            public Sprite Icon;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        [SerializeField] private List<RoleEntry> roles = new List<RoleEntry>();

        public RoleEntry FindRole(HeroRole role) => roles.Find(entry => entry.Role == role);

        public Entry Find(GameElement element) => entries.Find(entry => entry.Element == element);
    }
}
