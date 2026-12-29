using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    public sealed class RechargeView : MonoBehaviour
    {
        [SerializeField] private TMP_InputField amount;
        [SerializeField] private Button tier100, tier500, tier1000, confirm, cancel, close;
        [SerializeField] private TMP_Text before, after, confirmLabel, error;
        public string AmountText => amount.text;
        public event Action<string> AmountChanged;
        public event Action ConfirmRequested, CancelRequested;
        private void Awake()
        {
            tier100.onClick.AddListener(Hundred); tier500.onClick.AddListener(FiveHundred);
            tier1000.onClick.AddListener(Thousand); confirm.onClick.AddListener(Confirm);
            cancel.onClick.AddListener(Cancel); close.onClick.AddListener(Cancel);
            amount.onValueChanged.AddListener(Change);
        }
        private void OnDestroy()
        {
            tier100.onClick.RemoveListener(Hundred); tier500.onClick.RemoveListener(FiveHundred);
            tier1000.onClick.RemoveListener(Thousand); confirm.onClick.RemoveListener(Confirm);
            cancel.onClick.RemoveListener(Cancel); close.onClick.RemoveListener(Cancel);
            amount.onValueChanged.RemoveListener(Change);
        }
        private void Hundred() { SetAmount("100"); }
        private void FiveHundred() { SetAmount("500"); }
        private void Thousand() { SetAmount("1000"); }
        public void SetAmount(string text) { amount.text = text; }
        private void Change(string value) { AmountChanged?.Invoke(value); }
        private void Confirm() { ConfirmRequested?.Invoke(); }
        private void Cancel() { CancelRequested?.Invoke(); }
        public void Render(long current, int value, bool valid, string reason)
        {
            before.text = current.ToString("N0");
            after.text = valid ? (current + value).ToString("N0") : "—";
            confirmLabel.text = valid ? "确认充值 " + value.ToString("N0") : "请输入有效金额";
            confirm.interactable = valid; error.text = reason;
        }
    }
}
