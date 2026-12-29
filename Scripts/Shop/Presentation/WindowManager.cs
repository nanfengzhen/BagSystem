using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace BagSystem.Shop
{
    public enum ExchangePage { Main, Shop, Inventory }

    // 普通页面互斥，确认层始终高于充值层；隐藏 UI 不销毁应用服务。
    public sealed class WindowManager : MonoBehaviour
    {
        [SerializeField] private GameObject uiRoot, mainPage, shopPage, inventoryPage, rechargeLayer;
        [SerializeField] private Button mainTab, shopTab, inventoryTab, rechargeButton, closeButton;
        [SerializeField] private Image[] tabBackgrounds;
        [SerializeField] private GameObject[] tabUnderlines;
        [SerializeField] private Sprite tabNormal, tabSelected;
        [SerializeField] private TMP_Text balanceLabel, saveStatus;
        [SerializeField] private ConfirmDialogView dialog;
        [SerializeField] private CanvasGroup[] pageInputGroups;
        [SerializeField] private CanvasGroup rechargeInputGroup;
        [SerializeField] private GameObject rechargeFirstSelected;
        public ExchangePage CurrentPage { get; private set; }
        public bool IsRechargeOpen => rechargeLayer.activeSelf;
        public ConfirmDialogView Dialog => dialog;
        public string PersistenceError { get; private set; }
        public event Action<ExchangePage> PageChanged;
        public event Action<bool> RechargeChanged;
        public event Action CloseRequested;

        private void Awake()
        {
            dialog.VisibilityChanged += ModalChanged;
            mainTab.onClick.AddListener(Main);
            shopTab.onClick.AddListener(Shop);
            inventoryTab.onClick.AddListener(Inventory);
            rechargeButton.onClick.AddListener(OpenRecharge);
            closeButton.onClick.AddListener(Back);
        }
        private void Update() { if (uiRoot.activeInHierarchy && Input.GetKeyDown(KeyCode.Escape)) Back(); }
        private void OnDestroy()
        {
            dialog.VisibilityChanged -= ModalChanged;
            mainTab.onClick.RemoveListener(Main); shopTab.onClick.RemoveListener(Shop);
            inventoryTab.onClick.RemoveListener(Inventory); rechargeButton.onClick.RemoveListener(OpenRecharge);
            closeButton.onClick.RemoveListener(Back);
        }
        private void Main() { ShowPage(ExchangePage.Main); }
        private void Shop() { ShowPage(ExchangePage.Shop); }
        private void Inventory() { ShowPage(ExchangePage.Inventory); }
        public void ShowPage(ExchangePage page)
        {
            if (dialog.IsOpen || IsRechargeOpen) return;
            uiRoot.SetActive(true);
            CurrentPage = page;
            mainPage.SetActive(page == ExchangePage.Main);
            shopPage.SetActive(page == ExchangePage.Shop);
            inventoryPage.SetActive(page == ExchangePage.Inventory);
            for (int i = 0; i < tabBackgrounds.Length; i++)
            {
                tabBackgrounds[i].sprite = i == (int)page ? tabSelected : tabNormal;
                tabUnderlines[i].SetActive(i == (int)page);
            }
            PageChanged?.Invoke(page);
            UpdateInputScope();
        }
        public void OpenRecharge()
        {
            if (dialog.IsOpen || IsRechargeOpen) return;
            rechargeLayer.SetActive(true);
            RechargeChanged?.Invoke(true);
            UpdateInputScope();
        }
        public void CloseRecharge()
        {
            if (!IsRechargeOpen) return;
            RechargeChanged?.Invoke(false);
            rechargeLayer.SetActive(false);
            UpdateInputScope();
        }
        private void ModalChanged(bool open) { UpdateInputScope(); }
        private void UpdateInputScope()
        {
            bool modal = dialog.IsOpen;
            bool recharge = IsRechargeOpen;
            foreach (var group in pageInputGroups) group.interactable = !modal && !recharge;
            rechargeInputGroup.interactable = !modal;
            var events = EventSystem.current;
            if (events != null)
            {
                events.SetSelectedGameObject(null);
                events.SetSelectedGameObject(modal ? dialog.DefaultSelection : recharge ? rechargeFirstSelected : mainTab.gameObject);
            }
        }
        public void Back()
        {
            if (dialog.IsOpen) { dialog.Hide(); return; }
            if (IsRechargeOpen) { CloseRecharge(); return; }
            if (CurrentPage != ExchangePage.Main) ShowPage(ExchangePage.Main);
            else CloseRequested?.Invoke();
        }
        public void HideUI() { uiRoot.SetActive(false); }
        public void RenderBalance(long value) { balanceLabel.text = value.ToString("N0"); }
        public void SetSaveError(string error)
        {
            PersistenceError = error;
            saveStatus.text = string.IsNullOrEmpty(error) ? string.Empty : "进度未保存：" + error;
        }
        public void ShowResult(string title, string message)
        {
            if (!string.IsNullOrEmpty(PersistenceError)) message += "\n\n进度未保存：" + PersistenceError;
            dialog.ShowMessage(title, message);
        }
        public void BlockPages()
        {
            mainPage.SetActive(false); shopPage.SetActive(false); inventoryPage.SetActive(false);
            mainTab.interactable = shopTab.interactable = inventoryTab.interactable = rechargeButton.interactable = false;
        }
    }
}

