using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BagSystem.Shop
{
    [Serializable]
    public sealed class QuerySettings
    {
        [Min(1)] public int queryTimeoutMilliseconds = 10000;
    }

    // Local data is already in memory. Only resource loading needs an asynchronous wait.
    public sealed class LocalQueryService
    {
        private readonly ShopCatalog catalog;
        private readonly PlayerState state;
        private readonly QuerySettings settings;
        public int QueryTimeoutMilliseconds => settings.queryTimeoutMilliseconds;

        public LocalQueryService(ShopCatalog catalog, PlayerState state, QuerySettings settings)
        {
            this.catalog = catalog;
            this.state = state;
            this.settings = settings;
        }

        public UniTask<IReadOnlyList<ShopProduct>> QueryProductsAsync(ShopCategory category, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var result = new List<ShopProduct>();
            foreach (var product in catalog.Products)
                if (category == ShopCategory.All || product.category == category) result.Add(product);
            return UniTask.FromResult<IReadOnlyList<ShopProduct>>(result.AsReadOnly());
        }

        public UniTask<IReadOnlyList<InventorySlot>> QueryInventoryAsync(ShopCategory category, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var result = new List<InventorySlot>();
            foreach (var slot in state.Inventory.Slots)
                if (category == ShopCategory.All || catalog.FindProduct(slot.ProductId).category == category) result.Add(slot);
            return UniTask.FromResult<IReadOnlyList<InventorySlot>>(result.AsReadOnly());
        }
    }
}
