using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    public sealed class ConfirmDialogView : MonoBehaviour
    {
        [SerializeField] private GameObject overlay;
        [SerializeField] private TMP_Text heading, body, confirmLabel, cancelLabel;
        [SerializeField] private Button confirm, cancel, close;
        private Action confirmed;
        private object owner;
        public bool IsOwnedBy(object value) => IsOpen && ReferenceEquals(owner, value);
        public bool IsOpen => overlay.activeSelf;
        public GameObject DefaultSelection => confirm.gameObject;
        public event Action<bool> VisibilityChanged;
        private void Awake()
        { confirm.onClick.AddListener(Confirm); cancel.onClick.AddListener(Hide); close.onClick.AddListener(Hide); }
        private void OnDestroy()
        {
            if (confirm != null) confirm.onClick.RemoveListener(Confirm);
            if (cancel != null) cancel.onClick.RemoveListener(Hide);
            if (close != null) close.onClick.RemoveListener(Hide);
        }

        public void ShowPurchase(ShopProduct product, int quantity, long total, Action onConfirm)
        {
            ShowConfirmation("确认购买", product.displayName + "  ×  " + quantity
                + "\n\n合计  " + total.ToString("N0") + " 金币\n\n确认后扣除金币并放入背包。", onConfirm);
        }

        public void ShowConfirmation(string title, string message, Action onConfirm)
        {
            owner = null;
            heading.text = title; body.text = message;
            confirmLabel.text = "确认"; cancelLabel.text = "取消";
            cancel.gameObject.SetActive(true); confirmed = onConfirm;
            overlay.SetActive(true); VisibilityChanged?.Invoke(true);
        }

        public void ShowRetry(string title, string message, Action onRetry, object owner = null)
        {
            ShowConfirmation(title, message, onRetry);
            this.owner = owner;
            confirmLabel.text = "重试"; cancelLabel.text = "关闭";
        }

        public void ShowMessage(string title, string message)
        {
            owner = null;
            heading.text = title; body.text = message;
            confirmLabel.text = "知道了"; confirmed = null;
            cancel.gameObject.SetActive(false); overlay.SetActive(true); VisibilityChanged?.Invoke(true);
        }

        private void Confirm()
        {
            // 先清除回调再执行，结果弹窗的下一次确认不会重复提交。
            var callback = confirmed;
            Hide(); callback?.Invoke();
        }

        public void Hide() { owner = null; confirmed = null; overlay.SetActive(false); VisibilityChanged?.Invoke(false); }
    }
}

