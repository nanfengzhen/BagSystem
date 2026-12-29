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
        [SerializeField] private UIPanelTransition transition;
        private Action confirmed;
        private object owner;
        public bool IsOwnedBy(object value) => IsOpen && ReferenceEquals(owner, value);
        public bool IsOpen => overlay.activeSelf && !transition.IsClosing;
        public bool BlocksInput => overlay.activeSelf;
        public bool CanInteract => IsOpen && transition.IsReady;
        public GameObject DefaultSelection => CanInteract ? confirm.gameObject : null;
        public event Action<bool> VisibilityChanged;
        private void Awake()
        {
            confirm.onClick.AddListener(Confirm);
            cancel.onClick.AddListener(Hide);
            close.onClick.AddListener(Hide);
            transition.Changed += TransitionChanged;
        }
        private void OnDestroy()
        {
            if (transition != null) transition.Changed -= TransitionChanged;
            if (confirm != null) confirm.onClick.RemoveListener(Confirm);
            if (cancel != null) cancel.onClick.RemoveListener(Hide);
            if (close != null) close.onClick.RemoveListener(Hide);
        }
        private void TransitionChanged() { VisibilityChanged?.Invoke(BlocksInput); }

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
            cancel.gameObject.SetActive(true);
            confirmed = onConfirm;
            transition.Show();
        }
        public void ShowRetry(string title, string message, Action onRetry, object owner = null)
        {
            ShowConfirmation(title, message, onRetry);
            this.owner = owner;
            confirmLabel.text = "重试"; cancelLabel.text = "关闭";
        }
        public void ShowMessage(string title, string message)
        {
            owner = null; confirmed = null;
            heading.text = title; body.text = message;
            confirmLabel.text = "知道了";
            cancel.gameObject.SetActive(false);
            transition.Show();
        }
        private void Confirm()
        {
            if (!CanInteract) return;
            // Consume the action before the fade: a result may take over this same layer.
            var callback = confirmed;
            Hide();
            callback?.Invoke();
        }
        public void Hide()
        {
            if (!IsOpen) return;
            owner = null; confirmed = null;
            transition.Hide(null);
        }
        public void HideImmediate()
        {
            owner = null; confirmed = null;
            transition.HideImmediate();
            TransitionChanged();
        }
    }
}
