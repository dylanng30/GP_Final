using System.Collections.Generic;
using UnityEngine;

namespace Game.Gacha
{
    /// <summary>Cấu hình một banner triệu hồi: giá, bảo hiểm và bảng rơi.</summary>
    [CreateAssetMenu(fileName = "GachaBanner", menuName = "SO/Gacha/Banner")]
    public class GachaBannerSO : ScriptableObject
    {
        [Min(1)] public int PityLimit = 40;
        [Min(0)] public int CrystalsPerPull = 160;

        [Tooltip("Hero đã sở hữu thì đổi thành số tinh thể này")]
        [Min(0)] public int DuplicateHeroCrystals = 80;

        [Header("--- QUÀ KHỞI ĐẦU ---")]
        [Tooltip("Phát một lần cho mỗi save, vì game chưa có nguồn nào cho vé và tinh thể")]
        [Min(0)] public int StarterTickets = 12;
        [Min(0)] public int StarterCrystals = 1280;

        public List<GachaDrop> Pool = new List<GachaDrop>();
    }
}
