using System;

namespace BagSystem.Shop
{
    public sealed class MainPresenter : IDisposable
    {
        private readonly MainView view;
        private readonly EconomyService economy;
        private readonly WindowManager windows;
        private readonly ShopProduct potion;
        private bool open;
        public MainPresenter(MainView view, EconomyService economy, WindowManager windows, ShopProduct potion)
        { 
            this.view = view; 
            this.economy = economy; 
            this.windows = windows; 
            this.potion = potion; 
        }

        //刷新
        public void Open()
        {
            if (open) { Refresh(); return; }
            open = true;
            economy.StateChanged += Refresh;
            view.ShopRequested += Shop; 
            view.InventoryRequested += Inventory;
            Refresh();
        }

        //切换界面，把主界面相关事件注销
        public void Close()
        {
            if (!open) return;
            open = false; 
            economy.StateChanged -= Refresh;
            view.ShopRequested -= Shop; 
            view.InventoryRequested -= Inventory;
        }
        //刷新
        private void Refresh() 
        {
            view.Render(economy.State, potion); 
        }
        //切换到商店
        private void Shop() 
        {
            windows.ShowPage(ExchangePage.Shop);
        }
        //切换到仓库
        private void Inventory() 
        {
            windows.ShowPage(ExchangePage.Inventory); 
        }
        public void Dispose() { Close(); }
    }
}
