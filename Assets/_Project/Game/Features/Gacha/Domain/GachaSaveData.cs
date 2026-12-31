using System;
using System.Collections.Generic;

namespace Game.Gacha
{
    [Serializable]
    public class GachaSaveData
    {
        public int Pity;

        /// <summary>Mới nhất nằm đầu.</summary>
        public List<GachaRecord> History = new List<GachaRecord>();
    }

    [Serializable]
    public class GachaRecord
    {
        public string Name;
        public GachaTier Tier;
        public string Time;
    }
}
