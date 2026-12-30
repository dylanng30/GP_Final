using System.Collections.Generic;
using Dylanng;  
using Game.Data.Item;
using UnityEngine;

namespace Game.Managers.Item
{
    public class ItemDataManager : ManagerBase
    {
        [SerializeField] private ItemLocalDataSO localData;
        [SerializeField] private ItemRemoteData remoteData;
        
        // Cache
        private Dictionary<string, ItemAsset> _assetDic;
        private Dictionary<string, BaseItemData> _localItemDataDic;
        private Dictionary<string, BaseItemData> _remoteItemDataDic;
        
        public override void Initialize()
        {
            // Load item assets
            _assetDic = new Dictionary<string, ItemAsset>();
            foreach (var asset in localData.ItemAssets)
            {
                _assetDic[asset.ItemId] = asset;
            }
            
            // Load item data
            _localItemDataDic = new Dictionary<string, BaseItemData>();
            foreach (var equipmentItem in localData.LocalItemData.EquipmentItems)
            {
                _localItemDataDic[equipmentItem.ItemId] = equipmentItem;
            }

            foreach (var luckyBoxItem in localData.LocalItemData.LuckyBoxItems)
            {
                _localItemDataDic[luckyBoxItem.ItemId] = luckyBoxItem;
            }

            foreach (var generalItem in localData.LocalItemData.GeneralItems)
            {
                _localItemDataDic[generalItem.ItemId] = generalItem;
            }

            ServiceLocator.Register<ItemDataManager>(this);
        }

        #region ---Assets---
        public GameObject GetItemModel(string itemId)
            => _assetDic.TryGetValue(itemId, out var asset) ? asset.ItemPrefab : null;
        
        public Sprite GetItemSprite(string itemId)
            => _assetDic.TryGetValue(itemId, out var asset) ? asset.ItemSprite : null;
        #endregion

        #region ---Item Data---
        public BaseItemData GetItemData(string itemId)
        {
            if (_remoteItemDataDic != null && _remoteItemDataDic.TryGetValue(itemId, out var remoteItemData))
            {
                return remoteItemData;
            }
            
            return _localItemDataDic.TryGetValue(itemId, out var localItemData) ? localItemData : null;
        }
        #endregion
    }
}