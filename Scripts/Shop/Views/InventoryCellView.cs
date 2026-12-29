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

        private string slotId;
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
            iconBinding?.Dispose();
            if (button != null) button.onClick.RemoveListener(HandleClick);
            onClick = null;
        }

        private void OnDisable()
        {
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
            Action<string> onClick)
        {
            if (product == null)
            {
                Clear();
                return;
            }

            hasItem = true;
            this.slotId = slotId;
            this.onClick = onClick;
            EnsureIconBinding().Bind(product, slotId + ":" + product.productId);
            quantityLabel.text = quantity.ToString();
            quantityLabel.enabled = true;
            quantityBadge.SetActive(true);
            button.interactable = true;
            SetSelected(selected);
        }

        public void Clear()
        {
            EnsureIconBinding().Clear();
            hasItem = false;
            slotId = null;
            onClick = null;
            quantityLabel.text = string.Empty;
            quantityLabel.enabled = false;
            quantityBadge.SetActive(false);
            button.interactable = false;
            SetSelected(false);
        }

        public void SetSelected(bool selected)
        {
            selectionBorder.SetActive(hasItem && selected);
        }
    }
}

