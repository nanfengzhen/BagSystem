using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BagSystem.Shop
{
    public sealed class InventoryPresenter : IDisposable
    {
        private readonly InventoryView view;
        private readonly ShopCatalog catalog;
        private readonly EconomyService economy;
        private readonly WindowManager windows;
        private readonly LocalQueryService queries;
        private readonly object queryDialogOwner = new object();
        private IReadOnlyList<InventorySlot> filtered = Array.Empty<InventorySlot>();
        private CancellationTokenSource session, request;
        private int sessionVersion, requestVersion;
        private ShopCategory category;
        private string selectedId;
        private bool open, loading;
        private bool animateSelection;
        private float savedScrollOffset;

        public string SelectedSlotId => selectedId;

        public InventoryPresenter(InventoryView view, ShopCatalog catalog, EconomyService economy,
            WindowManager windows, LocalQueryService queries)
        {
            this.view = view; this.catalog = catalog; this.economy = economy;
            this.windows = windows; this.queries = queries;
        }

        public void Open()
        {
            if (open) { Refresh(); return; }
            open = true;
            sessionVersion++;
            session = new CancellationTokenSource();
            economy.StateChanged += Refresh;
            view.CategoryRequested += SelectCategory;
            view.UseRequested += RequestUse;
            view.RetryRequested += Retry;
            StartQuery(false);
        }

        public void SelectCategory(ShopCategory value)
        {
            if (!open) return;
            category = value;
            selectedId = null;
            view.Quantity.SetQuantity(1);
            StartQuery(true);
        }

        private void Refresh() { if (open) StartQuery(false); }
        private void Retry() { if (open) StartQuery(false); }

        private void StartQuery(bool resetScroll)
        {
            if (!loading && view.Grid.ItemCount > 0) savedScrollOffset = view.Grid.ScrollOffset;
            if (resetScroll) savedScrollOffset = 0f;
            if (windows.Dialog.IsOwnedBy(queryDialogOwner)) windows.Dialog.Hide();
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
                filtered = Array.Empty<InventorySlot>();
                view.Grid.SetItems(0, null);
                view.RenderDetail(null, null);
                view.RenderQueryState(QueryViewState.Loading, "正在加载背包…");
                view.RenderStatus(economy.State, catalog, category);
                timer = timeout.CancelAfterSlim(TimeSpan.FromMilliseconds(queries.QueryTimeoutMilliseconds), DelayType.Realtime);
                var result = await queries.QueryInventoryAsync(category, linked.Token);
                await view.Grid.EnsureReadyAsync(linked.Token);
                if (!IsCurrent(pageSession, version)) return;
                filtered = result;
                if (Selected() == null)
                {
                    selectedId = result.Count == 0 ? null : result[0].SlotId;
                    view.Quantity.SetQuantity(1);
                }
                view.RenderQueryState(result.Count == 0 ? QueryViewState.Empty : QueryViewState.Success,
                    result.Count == 0 ? "这个分类暂无物品。" : string.Empty);
                view.RenderStatus(economy.State, catalog, category);
                int count = category == ShopCategory.All ? economy.State.Inventory.Capacity : result.Count;
                animateSelection = priorSelectedId != selectedId;
                view.Grid.SetItems(count, Bind, resetScroll, savedScrollOffset);
                RenderSelected();
            }
            catch (OperationCanceledException)
            {
                if (IsCurrent(pageSession, version) && timeout.IsCancellationRequested && !pageToken.IsCancellationRequested)
                    ShowQueryFailure(pageSession, version, "背包查询超时，请重试。");
            }
            catch (Exception exception)
            {
                if (IsCurrent(pageSession, version))
                    ShowQueryFailure(pageSession, version, "背包加载失败：" + exception.Message);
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
            filtered = Array.Empty<InventorySlot>();
            view.Grid.SetItems(0, null);
            view.RenderDetail(null, null);
            view.RenderQueryState(QueryViewState.Failed, message);
            if (windows.CurrentPage != ExchangePage.Inventory || windows.Dialog.BlocksInput || windows.IsRechargeOpen) return;
            windows.Dialog.ShowRetry("查询失败", message, () =>
            {
                if (IsCurrent(pageSession, version) && windows.CurrentPage == ExchangePage.Inventory &&
                    !windows.Dialog.IsOpen && !windows.IsRechargeOpen) Retry();
            }, queryDialogOwner);
        }

        private InventorySlot Selected()
        {
            foreach (var slot in filtered) if (slot.SlotId == selectedId) return slot;
            return null;
        }

        private void Bind(InventoryCellView cell, int index)
        {
            view.ConfigureCell(cell);
            if (index >= filtered.Count) { cell.Bind(null, null, 0, false, null); return; }
            var slot = filtered[index];
            cell.Bind(catalog.FindProduct(slot.ProductId), slot.SlotId, slot.Quantity, slot.SlotId == selectedId, Select, animateSelection);
        }

        private void Select(string id)
        {
            if (!open || loading) return;
            foreach (var slot in filtered)
            {
                if (slot.SlotId != id) continue;
                selectedId = id;
                view.Quantity.SetQuantity(1);
                animateSelection = true;
                view.Grid.RefreshVisible();
                RenderSelected();
                return;
            }
        }

        private void RenderSelected()
        {
            var slot = Selected();
            view.RenderDetail(slot == null ? null : catalog.FindProduct(slot.ProductId), slot);
        }

        public void RequestUse()
        {
            if (!open || loading || windows.Dialog.BlocksInput || windows.IsRechargeOpen) return;
            var slot = Selected();
            if (slot == null) return;
            var product = catalog.FindProduct(slot.ProductId);
            int count = view.Quantity.Value;
            string id = slot.SlotId;
            int pageSession = sessionVersion;
            windows.Dialog.ShowConfirmation("确认使用", product.displayName + " × " + count + "\n\n使用后恢复角色生命值。", () =>
            {
                if (!open || sessionVersion != pageSession) return;
                var result = economy.UseItem(id, count);
                if (result.Succeeded) view.PlayUseFeedback();
                windows.ShowResult(result.Succeeded ? "使用成功" : "使用失败", result.Message);
            });
        }

        private static void ReportUnhandledException(Exception exception) { Debug.LogException(exception); }

        public void Close() { Close(true); }

        private void Close(bool render)
        {
            if (!open) return;
            if (render && !loading && view != null && view.Grid.ItemCount > 0) savedScrollOffset = view.Grid.ScrollOffset;
            open = false;
            sessionVersion++;
            requestVersion++;
            if (windows != null && windows.Dialog != null && windows.Dialog.IsOwnedBy(queryDialogOwner)) windows.Dialog.Hide();
            session.Cancel();
            session.Dispose();
            session = null;
            request = null;
            loading = false;
            filtered = Array.Empty<InventorySlot>();
            economy.StateChanged -= Refresh;
            view.CategoryRequested -= SelectCategory;
            view.UseRequested -= RequestUse;
            view.RetryRequested -= Retry;
            if (render && view != null)
            {
                view.Grid.SetItems(0, null);
                view.RenderDetail(null, null);
            }
        }

        public void Dispose() { Close(false); }
    }
}
