using System;
using System.Globalization;

namespace BagSystem.Shop
{
    public sealed class RechargePresenter : IDisposable
    {
        private readonly RechargeView view;
        private readonly EconomyService economy;
        private readonly WindowManager windows;
        private bool open;
        public RechargePresenter(RechargeView view, EconomyService economy, WindowManager windows)
        { this.view = view; this.economy = economy; this.windows = windows; }
        public void Open()
        {
            if (open) return;
            open = true; view.AmountChanged += Changed;
            view.ConfirmRequested += Confirm; view.CancelRequested += Cancel;
            economy.StateChanged += Refresh;
            view.SetAmount("100"); Refresh();
        }
        public void Close()
        {
            if (!open) return;
            open = false; view.AmountChanged -= Changed;
            view.ConfirmRequested -= Confirm; view.CancelRequested -= Cancel;
            economy.StateChanged -= Refresh;
        }
        private bool Validate(out int amount, out string error)
        {
            string text = view.AmountText;
            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out amount) || amount <= 0)
            { error = "请输入 1 至 2,147,483,647 之间的正整数。"; return false; }
            if (economy.State.Wallet.Balance > long.MaxValue - amount)
            { error = "余额将超出上限，请减少充值金额。"; return false; }
            error = string.Empty; return true;
        }
        private void Changed(string text) { Refresh(); }
        private void Refresh()
        { int amount; string error; bool valid = Validate(out amount, out error); view.Render(economy.State.Wallet.Balance, amount, valid, error); }
        private void Confirm()
        {
            if (!open) return;
            int amount; string error;
            if (!Validate(out amount, out error)) { Refresh(); return; }
            // 先关闭并解绑，重复点击和结果弹窗都不会再次提交。
            windows.CloseRecharge();
            var result = economy.Recharge(amount);
            if (result.Succeeded) windows.PlayBalanceFeedback();
            if (!result.Succeeded || !string.IsNullOrEmpty(windows.PersistenceError))
                windows.ShowResult(result.Succeeded ? "充值成功" : "充值失败", result.Message);
        }
        private void Cancel() { windows.CloseRecharge(); }
        public void Dispose() { Close(); }
    }
}
