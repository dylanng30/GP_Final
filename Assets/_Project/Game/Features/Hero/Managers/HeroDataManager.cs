using System;
using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Data.Hero;
using Game.Gameplay.Entities;
using Game.Utilities;
using UnityEngine;

namespace Game.Managers.Hero
{
    public class HeroDataManager : ManagerBase
    {
        // Đội hình khi chưa có save (000000 Fire, 000001 Wood, 000002 Earth, 000003 Metal, 000004 Water). Slot đầu là hero được điều khiển.
        private static readonly string[] DefaultPartyHeroIds = { "hero_000000", "hero_000003", "hero_000004" };

        [SerializeField] private HeroLocalDataSO localData;
        [SerializeField] private HeroRemoteData remoteData;

        public HeroSaveData SaveData { get; private set; }

        // Cache
        private Dictionary<string, HeroAsset> _assetDic;
        private Dictionary<string, BaseHeroData> _localHeroDataDic;
        private Dictionary<string, BaseHeroData> _remoteHeroDataDic;
        
        public bool IsRemoteDataLoaded => remoteData != null && remoteData.HeroData != null && remoteData.HeroData.Count > 0;

        public override void Initialize()
        {
            _assetDic = new Dictionary<string, HeroAsset>();
            foreach (var asset in localData.HeroAssets)
            {
                _assetDic[asset.HeroId] = asset;
            }
            
            _localHeroDataDic = new Dictionary<string, BaseHeroData>();
            foreach (var baseHeroData in localData.HeroData)
            {
                _localHeroDataDic[baseHeroData.HeroId] = baseHeroData;
            }

            if (!IsRemoteDataLoaded)
            {
                GameLogger.LogError("[HeroDataManager] Remote hero data failed to load or is empty!");
                return;
            }

            var storageService = ServiceLocator.Get<IDataStorageService>();
            if (storageService == null)
            {
                storageService = new DataStorageService();
                storageService.Initialize();
                ServiceLocator.Register<IDataStorageService>(storageService);
            }

            _remoteHeroDataDic = new Dictionary<string, BaseHeroData>();
            foreach (var baseHeroData in remoteData.HeroData)
            {
                _remoteHeroDataDic[baseHeroData.HeroId] = baseHeroData;
            }
            
            // load local data (TEMP) => Remote
            LoadLocalData();
            
            ServiceLocator.Register<HeroDataManager>(this);
        }

        #region ---Assets---
        public HeroInstance GetHeroModel(string heroId)
            => _assetDic.TryGetValue(heroId, out var asset) ? asset.HeroPrefab : null;
        
        public Sprite GetHeroSprite(string heroId)
            => _assetDic.TryGetValue(heroId, out var asset) ? asset.HeroAvatarSprite : null;

        /// <summary>Trả về toàn bộ HeroAsset (bao gồm AnimationConfig) theo heroId.</summary>
        public HeroAsset GetHeroAsset(string heroId)
            => _assetDic.TryGetValue(heroId, out var asset) ? asset : null;

        /// <summary>Id các hero có model để đưa vào trận, sắp theo id.</summary>
        public IReadOnlyList<string> GetPlayableHeroIds()
            => _assetDic.Values.Where(asset => asset.HeroPrefab != null).Select(asset => asset.HeroId).OrderBy(id => id).ToList();
        #endregion
        
        #region ---Hero Data---

        public BaseHeroData GetHeroData(string heroId)
        {
            if (_remoteHeroDataDic != null && _remoteHeroDataDic.TryGetValue(heroId, out var heroData))
            {
                return heroData;
            }
            
            return _localHeroDataDic.TryGetValue(heroId, out var hero) ? hero : null;
        }
        #endregion

        private void LoadLocalData()
        {
            var storageService = ServiceLocator.Get<IDataStorageService>();
            
            if (storageService.HasKey(Constants.HERO_KEY, StorageType.PlayerPrefs))
            {
                SaveData = storageService.Load<HeroSaveData>(Constants.HERO_KEY, StorageType.PlayerPrefs);
            }
            else
            {
                SaveData = new HeroSaveData();
            }

            if (SaveData.Heros == null)
            {
                SaveData.Heros = new List<HeroDataInstance>();
            }

            // Hero mới thêm vào dữ liệu thì bổ sung vào save. Cấp, đồ đang mặc và đội hình đã lưu được giữ nguyên.
            bool hasSavedParty = SaveData.Heros.Exists(hero => hero.IsPartyMemeber);
            foreach (var baseHero in remoteData.HeroData)
            {
                HeroDataInstance saved = SaveData.Heros.Find(hero => hero.HeroId == baseHero.HeroId);
                if (saved == null)
                {
                    saved = new HeroDataInstance { HeroId = baseHero.HeroId, HeroLevel = 1 };
                    SaveData.Heros.Add(saved);
                }

                // Chưa có cách mở khóa hero trong game nên mọi hero đều dùng được.
                saved.IsUnlocked = true;
                saved.HeroStarLevel = baseHero.HeroStarLevel;
                if (hasSavedParty) continue;

                saved.PartySlot = Array.IndexOf(DefaultPartyHeroIds, baseHero.HeroId);
                saved.IsPartyMemeber = saved.PartySlot >= 0;
            }

            Save();
        }

        /// <summary>Lưu đội hình theo thứ tự ô, bỏ qua ô trống.</summary>
        public void SaveParty(IReadOnlyList<string> heroIds)
        {
            foreach (HeroDataInstance hero in SaveData.Heros)
            {
                hero.PartySlot = heroIds.ToList().IndexOf(hero.HeroId);
                hero.IsPartyMemeber = hero.PartySlot >= 0;
            }
            Save();
        }

        public void Save()
        {
            var storageService = ServiceLocator.Get<IDataStorageService>();
            if (SaveData != null && storageService != null)
            {
                storageService.Save(Constants.HERO_KEY, SaveData, StorageType.PlayerPrefs);
            }
        }

        protected override void OnDestroy()
        {
            Save();
            
            base.OnDestroy();
        }
    }
    
    [Serializable]
    public class HeroRemoteData
    {
        public List<BaseHeroData> HeroData;
    }
}