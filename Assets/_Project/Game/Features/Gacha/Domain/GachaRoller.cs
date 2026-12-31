using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Gacha
{
    /// <summary>Bậc của lượt rút, cũng là màu mặt sau thẻ.</summary>
    public enum GachaTier
    {
        Silver, Blue, Gold
    }

    /// <summary>Một phần thưởng trong bảng rơi. Weight là tỉ lệ tương đối, không cần cộng đủ 100.</summary>
    [Serializable]
    public class GachaDrop
    {
        public string Id;
        public bool IsHero;
        public GachaTier Tier;
        public float Weight = 1f;
        public int Amount = 1;
    }

    public static class GachaRoller
    {
        /// <summary>
        /// Rút count lượt. pity là số lượt liên tiếp chưa ra bậc Gold, lượt thứ pityLimit chắc chắn ra Gold.
        /// </summary>
        /// <param name="random01">Trả về số trong [0, 1).</param>
        public static List<GachaDrop> Roll(IReadOnlyList<GachaDrop> pool, int count, int pityLimit, ref int pity, Func<float> random01)
        {
            var results = new List<GachaDrop>(count);
            for (int i = 0; i < count; i++)
            {
                pity++;
                IEnumerable<GachaDrop> candidates = pity >= pityLimit ? pool.Where(drop => drop.Tier == GachaTier.Gold) : pool;
                GachaDrop result = Pick(candidates.Where(drop => drop.Weight > 0f).ToList(), random01());
                if (result.Tier == GachaTier.Gold) pity = 0;
                results.Add(result);
            }
            return results;
        }

        /// <summary>Tỉ lệ phần trăm của một phần thưởng, chưa tính bảo hiểm.</summary>
        public static float GetPercent(IReadOnlyList<GachaDrop> pool, GachaDrop drop) => drop.Weight / pool.Sum(entry => entry.Weight) * 100f;

        private static GachaDrop Pick(IReadOnlyList<GachaDrop> candidates, float random)
        {
            if (candidates.Count == 0) throw new InvalidOperationException("Bảng rơi không có phần thưởng phù hợp.");

            float point = random * candidates.Sum(drop => drop.Weight);
            foreach (GachaDrop drop in candidates)
            {
                point -= drop.Weight;
                if (point < 0f) return drop;
            }
            // Sai số làm tròn có thể đẩy điểm rơi qua phần tử cuối.
            return candidates[candidates.Count - 1];
        }
    }
}
