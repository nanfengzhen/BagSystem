using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BagSystem.Shop
{
    // Inspector 开发开关；只影响等待与故障，不保存、不改动余额或库存。
    [Serializable]
    public sealed class QuerySimulationSettings
    {
        public bool enabled = true;
        [Min(0)] public int allDelayMilliseconds = 1500;
        [Min(0)] public int consumableDelayMilliseconds = 200;
        [Min(0)] public int equipmentDelayMilliseconds = 400;
        [Min(0)] public int materialDelayMilliseconds = 600;
        [Min(0)] public int iconDelayMilliseconds = 200;
        [Min(1)] public int queryTimeoutMilliseconds = 3000;
        [Min(0)] public int shopFailuresRemaining;
        [Min(0)] public int inventoryFailuresRemaining;

        internal int Delay(ShopCategory category)
        {
            if (!enabled) return 0;
            switch (category)
            {
                case ShopCategory.All: return allDelayMilliseconds;
                case ShopCategory.Consumable: return consumableDelayMilliseconds;
                case ShopCategory.Equipment: return equipmentDelayMilliseconds;
                case ShopCategory.Material: return materialDelayMilliseconds;
                default: throw new ArgumentOutOfRangeException(nameof(category));
            }
        }
    }

    // UniTask 在 Unity PlayerLoop 中等待；没有后台线程，也没有业务提交。
    public sealed class LocalQueryService
    {
        private readonly ShopCatalog catalog;
        private readonly PlayerState state;
        private readonly QuerySimulationSettings settings;
        public int QueryTimeoutMilliseconds => settings.queryTimeoutMilliseconds;

        public LocalQueryService(ShopCatalog catalog, PlayerState state, QuerySimulationSettings settings)
        {
            this.catalog = catalog;
            this.state = state;
            this.settings = settings;
        }

        public async UniTask<IReadOnlyList<ShopProduct>> QueryProductsAsync(ShopCategory category, CancellationToken token)
        {
            bool fail = settings.enabled && settings.shopFailuresRemaining > 0;
            if (fail) settings.shopFailuresRemaining--;
            await WaitAsync(settings.Delay(category), token);
            if (fail) throw new InvalidOperationException("模拟商品查询失败，请重试。");
            var result = new List<ShopProduct>();
            foreach (var product in catalog.Products)
                if (category == ShopCategory.All || product.category == category) result.Add(product);
            return result.AsReadOnly();
        }

        public async UniTask<IReadOnlyList<InventorySlot>> QueryInventoryAsync(ShopCategory category, CancellationToken token)
        {
            bool fail = settings.enabled && settings.inventoryFailuresRemaining > 0;
            if (fail) settings.inventoryFailuresRemaining--;
            await WaitAsync(settings.Delay(category), token);
            if (fail) throw new InvalidOperationException("模拟库存查询失败，请重试。");
            // 等待完成后才读当前库存；Slot 本身不可变，用稳定 ID 返回结果。
            var result = new List<InventorySlot>();
            foreach (var slot in state.Inventory.Slots)
                if (category == ShopCategory.All || catalog.FindProduct(slot.ProductId).category == category) result.Add(slot);
            return result.AsReadOnly();
        }

        public async UniTask<Sprite> LoadIconAsync(ShopProduct product, CancellationToken token)
        {
            await WaitAsync(settings.enabled ? settings.iconDelayMilliseconds : 0, token);
            return product.icon;
        }

        private static async UniTask WaitAsync(int milliseconds, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (milliseconds > 0)
                await UniTask.Delay(milliseconds, ignoreTimeScale: true, cancellationToken: token);
            token.ThrowIfCancellationRequested();
        }
    }
}
