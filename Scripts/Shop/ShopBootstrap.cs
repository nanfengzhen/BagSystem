using System;
using System.IO;
using UnityEngine;
using UnityEngine.Serialization;

namespace BagSystem.Shop
{
    // 常驻装配节点：先恢复存档，再创建唯一业务服务，UI 根隐藏时此节点仍然存活。
    public sealed class ShopBootstrap : MonoBehaviour
    {
        [SerializeField] private ShopCatalog catalog;
        [SerializeField] private ShopView view;
        [SerializeField] private MainView mainView;
        [SerializeField] private InventoryView inventoryView;
        [SerializeField] private RechargeView rechargeView;
        [SerializeField] private WindowManager windows;
        [SerializeField] private string healthPotionProductId;
        [SerializeField] private string saveFileName = "exchange-save.json";
        [SerializeField, Min(0)] private int initialBalance;
        [SerializeField, Min(1)] private int inventoryCapacity = 40;
        [SerializeField, Min(0)] private int initialHealth = 50;
        [SerializeField, Min(1)] private int maxHealth = 100;
        [FormerlySerializedAs("querySimulation"), SerializeField] private QuerySettings querySettings = new QuerySettings();
        public AddressableIconService Icons { get; private set; }
        public LocalQueryService Queries { get; private set; }
        private MainPresenter main;
        private ShopPresenter shop;
        private InventoryPresenter inventory;
        private RechargePresenter recharge;
        private LocalSaveService saves;
        private string startupError;
        public PlayerState State { get; private set; }
        public EconomyService Economy { get; private set; }
        public string SavePath => saves == null ? string.Empty : saves.Path;

        private void Awake()
        {
            if (catalog == null || view == null || mainView == null || inventoryView == null || rechargeView == null || windows == null)
                throw new InvalidOperationException("ShopBootstrap 缺少界面或配置引用。");
            try
            {
                saves = new LocalSaveService(Path.Combine(Application.persistentDataPath, saveFileName), catalog);  //初始持久化本地数据

                State = saves.LoadOrCreate(() => new PlayerState(initialBalance, inventoryCapacity, initialHealth, maxHealth));
                Economy = new EconomyService(catalog, State);
                Queries = new LocalQueryService(catalog, State, querySettings);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is InvalidOperationException)
            { startupError = exception.Message; }
        }
        private void Start()
        {
            windows.CloseRequested += CloseUI;
            if (startupError != null)
            {
                windows.BlockPages();
                windows.SetSaveError("恢复失败，原存档已保留。");
                windows.Dialog.ShowMessage("存档恢复失败", startupError + "\n\n未创建新进度，也不会覆盖原存档。请检查：\n" + SavePath);
                return;
            }
            Icons = new AddressableIconService();
            Icons.OpenSession();
            view.ConfigureIconLoader(Icons);
            inventoryView.ConfigureIconLoader(Icons);
            var potion = catalog.FindProduct(healthPotionProductId);        //找到所有生命药水
            main = new MainPresenter(mainView, Economy, windows, potion);
            shop = new ShopPresenter(catalog, view, Economy, windows, Queries);
            inventory = new InventoryPresenter(inventoryView, catalog, Economy, windows, Queries);
            recharge = new RechargePresenter(rechargeView, Economy, windows);
            Economy.StateChanged += OnStateChanged; // 唯一应用层保存订阅者。
            windows.PageChanged += PageChanged;
            windows.RechargeChanged += RechargeChanged;
            windows.RenderBalance(State.Wallet.Balance);
            windows.ShowPage(ExchangePage.Main);
        }
        private void PageChanged(ExchangePage page)
        {
            main.Close(); 
            shop.Close(); 
            inventory.Close();
            if (page == ExchangePage.Main) main.Open();
            else if (page == ExchangePage.Shop) shop.Open();
            else inventory.Open();
        }
        private void RechargeChanged(bool open) 
        { 
            if (open) recharge.Open(); 
            else recharge.Close();
        }
        private void OnStateChanged() 
        { 
            windows.RenderBalance(State.Wallet.Balance);
            SaveProgress(); 
        }

        //进行保存操作
        private bool SaveProgress()
        {
            if (State == null) return false;
            try 
            { 
                saves.Save(State); 
                windows.SetSaveError(null); 
                return true; 
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
            { 
                windows.SetSaveError(exception.Message); 
                return false; 
            }
        }
        private void CloseUI()
        {
            if (State == null) { windows.HideUI(); return; }
            if (!SaveProgress()) { windows.ShowResult("保存失败", "界面保持打开，请排除文件写入问题后重试关闭。"); return; }
            main.Close(); shop.Close(); inventory.Close();
            windows.HideUI();
            inventoryView.ClearCellSubscriptions();
            inventoryView.Grid.ClosePool();
            Icons.CloseSession();
        }
        public void OpenUI()
        {
            if (State == null || Icons == null) return;
            Icons.OpenSession();
            windows.ShowPage(ExchangePage.Main);
        }
        private void OnApplicationPause(bool paused) { if (paused && State != null) SaveProgress(); }

        //退出以后，进行保存json本地化信息
        private void OnApplicationQuit() { if (State != null) SaveProgress(); }
        private void OnDestroy()
        {
            if (Economy != null) Economy.StateChanged -= OnStateChanged;
            if (windows != null)
            { windows.CloseRequested -= CloseUI; windows.PageChanged -= PageChanged; windows.RechargeChanged -= RechargeChanged; }
            try
            {
                main?.Dispose(); shop?.Dispose(); inventory?.Dispose(); recharge?.Dispose();
            }
            finally
            {
                try
                {
                    if (inventoryView != null)
                    {
                        inventoryView.ClearCellSubscriptions();
                        inventoryView.Grid.ClosePool();
                    }
                }
                finally { Icons?.Dispose(); }
            }
        }
    }
}

