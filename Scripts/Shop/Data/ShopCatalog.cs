using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace BagSystem.Shop
{
    public enum ShopCategory { All, Consumable, Equipment, Material }
    public enum ItemUseEffect { None, RestoreHealth }

    [Serializable]
    public sealed class ShopProduct
    {
        public string productId;
        public string displayName;
        public AssetReferenceSprite iconReference;
        [TextArea(2, 5)] public string description;
        public string typeLabel;
        public ShopCategory category;
        [Min(1)] public int unitPrice = 10;
        [Min(1)] public int maxStack = 99;
        public ItemUseEffect useEffect;
        [Min(0)] public int restoreHealth;
        public Color typeColor = new Color(0.68f, 0.75f, 0.84f);
    }

    // 只保存商品静态配置，不再保存余额、持有量或已用格子等玩家状态。
    [CreateAssetMenu(menuName = "BagSystem/Shop Catalog", fileName = "ShopCatalog")]
    public sealed class ShopCatalog : ScriptableObject
    {
        [SerializeField] private List<ShopProduct> products = new List<ShopProduct>();
        [SerializeField, Min(1)] private int maxQuantity = 99;
        public IReadOnlyList<ShopProduct> Products => products;
        public int MaxQuantity => maxQuantity;

        public ShopProduct FindProduct(string productId)
        {
            foreach (var product in products)
                if (product.productId == productId) return product;
            return null;
        }

        public void Validate()
        {
            if (maxQuantity < 1)
                throw new InvalidOperationException("购买数量上限必须大于 0。");
            var ids = new HashSet<string>();
            foreach (var p in products)
            {
                if (p == null || string.IsNullOrWhiteSpace(p.productId) || !ids.Add(p.productId)
                    || p.iconReference == null || !p.iconReference.RuntimeKeyIsValid() || p.unitPrice < 1 || p.maxStack < 1)
                    throw new InvalidOperationException("商品配置有空ID、重复ID、缺失图标、无效价格或堆叠上限。");
                if (p.useEffect != ItemUseEffect.None && p.useEffect != ItemUseEffect.RestoreHealth)
                    throw new InvalidOperationException("存在本阶段不支持的物品效果：" + p.productId);
                if (p.restoreHealth < 0 || (p.useEffect == ItemUseEffect.RestoreHealth && p.restoreHealth < 1))
                    throw new InvalidOperationException("药水恢复量必须大于 0：" + p.productId);
            }
        }
    }
}
