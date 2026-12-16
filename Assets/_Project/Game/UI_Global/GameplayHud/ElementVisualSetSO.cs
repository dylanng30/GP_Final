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
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        public Entry Find(GameElement element) => entries.Find(entry => entry.Element == element);
    }
}
