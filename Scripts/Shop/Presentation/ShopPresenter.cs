using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BagSystem.Shop
{
    // 交易保持同步；列表查询只允许当前页面会话中的最新请求提交结果。
    public sealed class ShopPresenter : IDisposable
    {
        private readonly ShopCatalog catalog;
        private readonly ShopView view;
        private readonly EconomyService economy;
        private readonly WindowManager windows;
        private readonly LocalQueryService queries;
        private readonly object queryDialogOwner = new object();
        private CancellationTokenSource session, request;
        private IReadOnlyList<ShopProduct> products = Array.Empty<ShopProduct>();
        private ShopCategory category;
        private int sessionVersion, requestVersion;
        private bool open, loading;
        private ShopProduct selected;
        private string selectedId;
        private int quantity = 1;
        private float savedScrollOffset;

        public long TotalPrice => selected == null ? 0 : (long)selected.unitPrice * quantity;
        public event Action<string, int> PurchaseConfirmed;

        public ShopPresenter(ShopCatalog data, ShopView screen, EconomyService economy,
            WindowManager windows, LocalQueryService queries)
        {
            catalog = data; view = screen; this.economy = economy;
            this.windows = windows; this.queries = queries;
        }

        public void Open()
        {
            if (open) { RefreshState(); return; }
            catalog.Validate();
            open = true;
            sessionVersion++;
            session = new CancellationTokenSource();
            view.CategoryRequested += SelectCategory;
            view.ProductRequested += SelectProduct;
            view.QuantityChanged += ChangeQuantity;
            view.PurchaseRequested += RequestPurchase;
            view.RechargeRequested += ShowRecharge;
            view.InventoryRequested += ShowInventory;
            view.CloseRequested += ShowClose;
            view.RetryRequested += Retry;
            economy.StateChanged += RefreshState;
            view.Quantity.SetRange(1, catalog.MaxQuantity);
            SelectCategory(ShopCategory.All);
        }

        public void SelectCategory(ShopCategory value)
        {
            if (!open) return;
            category = value;
            selectedId = null;
            quantity = 1;
            view.Quantity.SetQuantity(quantity);
            StartQuery(true);
        }

        private void RefreshState() { if (open) StartQuery(); }
        private void Retry() { if (open) StartQuery(); }

        private void StartQuery(bool resetScroll = false)
        {
            if (windows.Dialog.IsOwnedBy(queryDialogOwner)) windows.Dialog.Hide();
            if (!loading && products.Count > 0) savedScrollOffset = view.ScrollOffset;
            if (resetScroll) savedScrollOffset = 0f;
            int version = ++requestVersion;
            request?.Cancel();
            QueryAsync(sessionVersion, version, session.Token, resetScroll).Forget(ReportUnhandledException);
        }

        private async UniTask QueryAsync(int pageSession, int version, CancellationToken pageToken, bool resetScroll)
        {
            var priorSelectedId = selectedId;
            var timeout = new CancellationTokenSource();
            var linked = CancellationTokenSource.CreateLinkedTokenSource(pageToken, timeout.Token);
            IDisposable timer = null;
            try
            {
                if (!IsCurrent(pageSession, version)) return;
                request = linked;
                loading = true;
                selected = null;
                products = Array.Empty<ShopProduct>();
                view.RenderQueryState(QueryViewState.Loading, "正在加载商品…");
                view.RenderProducts(products, category, false);
                view.Detail.Clear();
                view.RenderTotal(0, false);
                RenderStatus();
                timer = timeout.CancelAfterSlim(TimeSpan.FromMilliseconds(queries.QueryTimeoutMilliseconds), DelayType.Realtime);
                var result = await queries.QueryProductsAsync(category, linked.Token);
                if (!IsCurrent(pageSession, version)) return;
                products = result;
                view.RenderQueryState(result.Count == 0 ? QueryViewState.Empty : QueryViewState.Success,
                    result.Count == 0 ? "这个分类暂无商品。" : string.Empty);
                view.RenderProducts(result, category, resetScroll, savedScrollOffset);
                foreach (var product in result)
                    if (product.productId == selectedId) { selected = product; break; }
                if (selected == null && result.Count > 0)
                {
                    selected = result[0];
                    quantity = 1;
                    view.Quantity.SetQuantity(quantity);
                }
                selectedId = selected == null ? null : selected.productId;
                RenderSelected(priorSelectedId != selectedId);
                RenderStatus();
            }
            catch (OperationCanceledException)
            {
                if (IsCurrent(pageSession, version) && timeout.IsCancellationRequested && !pageToken.IsCancellationRequested)
                    ShowQueryFailure(pageSession, version, "商品查询超时，请重试。");
            }
            catch (Exception exception)
            {
                if (IsCurrent(pageSession, version))
                    ShowQueryFailure(pageSession, version, "商品加载失败：" + exception.Message);
            }
            finally
            {
                if (IsCurrent(pageSession, version)) { loading = false; request = null; }
                timer?.Dispose();
                linked.Dispose();
                timeout.Dispose();
            }
        }

        private bool IsCurrent(int pageSession, int version)
        { return open && sessionVersion == pageSession && requestVersion == version; }

        private void ShowQueryFailure(int pageSession, int version, string message)
        {
            if (!IsCurrent(pageSession, version)) return;
            selected = null;
            products = Array.Empty<ShopProduct>();
            view.RenderQueryState(QueryViewState.Failed, message);
            view.Detail.Clear();
            view.RenderTotal(0, false);
            if (windows.CurrentPage != ExchangePage.Shop || windows.Dialog.BlocksInput || windows.IsRechargeOpen) return;
            windows.Dialog.ShowRetry("查询失败", message, () =>
            {
                if (IsCurrent(pageSession, version) && windows.CurrentPage == ExchangePage.Shop &&
                    !windows.Dialog.IsOpen && !windows.IsRechargeOpen) Retry();
            }, queryDialogOwner);
        }

        public void SelectProduct(string id)
        {
            if (!open || loading) return;
            ShopProduct product = null;
            foreach (var candidate in products)
                if (candidate.productId == id) { product = candidate; break; }
            if (product == null) return;
            selected = product;
            selectedId = id;
            quantity = 1;
            view.Quantity.SetQuantity(quantity);
            RenderSelected();
        }

        private void RenderSelected(bool animate = true)
        {
            view.RenderSelection(selectedId, animate);
            if (selected == null) view.Detail.Clear();
            else view.Detail.Render(selected, economy.State.Inventory.GetOwned(selected.productId));
            view.RenderTotal(TotalPrice, selected != null);
        }

        public void ChangeQuantity(int value)
        {
            if (!open || loading || selected == null) return;
            quantity = Math.Max(1, Math.Min(catalog.MaxQuantity, value));
            view.RenderTotal(TotalPrice, true);
        }

        public void RequestPurchase()
        {
            if (!open || loading || selected == null || view.Dialog.BlocksInput || windows.IsRechargeOpen) return;
            var product = selected;
            int count = quantity;
            int pageSession = sessionVersion;
            view.Dialog.ShowPurchase(product, count, TotalPrice, () =>
            {
                if (!open || sessionVersion != pageSession) return;
                var result = economy.Purchase(product.productId, count);
                if (result.Succeeded)
                {
                    windows.PlayBalanceFeedback();
                    PurchaseConfirmed?.Invoke(product.productId, count);
                }
                windows.ShowResult(result.Succeeded ? "购买成功" : "购买失败", result.Message);
            });
        }

        private void ShowRecharge() { windows.OpenRecharge(); }

        public EconomyResult UseItem(string slotId, int count)
        {
            var result = economy.UseItem(slotId, count);
            windows.ShowResult(result.Succeeded ? "使用成功" : "使用失败", result.Message);
            return result;
        }

        private void RenderStatus()
        {
            var state = economy.State;
            view.RenderStatus(state.Wallet.Balance, state.Inventory.UsedSlots, state.Inventory.Capacity);
        }

        private void ShowInventory() { windows.ShowPage(ExchangePage.Inventory); }
        private void ShowClose() { windows.Back(); }
        private static void ReportUnhandledException(Exception exception) { Debug.LogException(exception); }

        public void Close() { Close(true); }

        private void Close(bool render)
        {
            if (!open) return;
            open = false;
            sessionVersion++;
            requestVersion++;
            if (windows != null && windows.Dialog != null && windows.Dialog.IsOwnedBy(queryDialogOwner)) windows.Dialog.Hide();
            session.Cancel();
            session.Dispose();
            session = null;
            request = null;
            loading = false;
            selected = null;
            products = Array.Empty<ShopProduct>();
            economy.StateChanged -= RefreshState;
            view.CategoryRequested -= SelectCategory;
            view.ProductRequested -= SelectProduct;
            view.QuantityChanged -= ChangeQuantity;
            view.PurchaseRequested -= RequestPurchase;
            view.RechargeRequested -= ShowRecharge;
            view.InventoryRequested -= ShowInventory;
            view.CloseRequested -= ShowClose;
            view.RetryRequested -= Retry;
            if (render && view != null)
            {
                view.RenderProducts(products, category, false);
                view.Detail.Clear();
                view.RenderTotal(0, false);
            }
        }

        public void Dispose() { Close(false); }
    }
}
