using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    public sealed class InventoryCellView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text quantityLabel;
        [SerializeField] private GameObject selectionBorder, quantityBadge;
        [SerializeField] private UISelectionFeedback selectionFeedback;

        private string slotId;
        private string productId;
        private Action<string> onClick;
        private bool hasItem;
        private AddressableIconBinding iconBinding;
        public event Action<string> IconFailed;

        private void Awake()
        {
            button.onClick.AddListener(HandleClick);
        }

        private void OnDestroy()
        {
            ResetFeedback();
            iconBinding?.Dispose();
            if (button != null) button.onClick.RemoveListener(HandleClick);
            onClick = null;
        }

        private void OnDisable()
        {
            ResetFeedback();
            iconBinding?.Clear();
        }

        public void ConfigureIconLoader(AddressableIconService loader)
        {
            EnsureIconBinding().Configure(loader);
        }

        private AddressableIconBinding EnsureIconBinding()
        {
            if (iconBinding == null)
            {
                iconBinding = new AddressableIconBinding(icon, this);
                iconBinding.Failed += OnIconFailed;
            }
            return iconBinding;
        }

        private void OnIconFailed(string message) { IconFailed?.Invoke(message); }

        private void HandleClick()
        {
            onClick?.Invoke(slotId);
        }

        public void Bind(ShopProduct product, string slotId, int quantity, bool selected,
            Action<string> onClick, bool animateSelection = true)
        {
            if (product == null)
            {
                Clear();
                return;
            }

            if (this.slotId != slotId || productId != product.productId) ResetFeedback();
            hasItem = true;
            this.slotId = slotId;
            productId = product.productId;
            this.onClick = onClick;
            EnsureIconBinding().Bind(product, slotId + ":" + product.productId);
            quantityLabel.text = quantity.ToString();
            quantityLabel.enabled = true;
            quantityBadge.SetActive(true);
            button.interactable = true;
            SetSelected(selected, animateSelection);
        }

        public void Clear()
        {
            ResetFeedback();
            EnsureIconBinding().Clear();
            hasItem = false;
            slotId = null;
            productId = null;
            onClick = null;
            quantityLabel.text = string.Empty;
            quantityLabel.enabled = false;
            quantityBadge.SetActive(false);
            button.interactable = false;
        }

        public void SetSelected(bool selected, bool animate = true)
        {
            selectionFeedback.SetSelected(hasItem && selected, animate);
        }

        private void ResetFeedback()
        {
            selectionFeedback.ResetFeedback();
            if (button is UIButtonFeedback feedback) feedback.ResetFeedback();
        }
    }
}
