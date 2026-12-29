using System;
using System.Threading;
using Cysharp.Threading.Tasks;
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
        private string productId;
        private Action<string> onClick;
        private bool hasItem;
        private LocalQueryService queries;
        private CancellationTokenSource iconCancellation;
        private int bindVersion;

        private void Awake()
        {
            button.onClick.AddListener(HandleClick);
        }

        private void OnDestroy()
        {
            CancelIconLoad();
            if (button != null) button.onClick.RemoveListener(HandleClick);
            onClick = null;
        }

        private void OnDisable()
        {
            CancelIconLoad();
        }

        public void ConfigureIconLoader(LocalQueryService queries)
        {
            this.queries = queries;
        }

        private void HandleClick()
        {
            onClick?.Invoke(slotId);
        }

        public void Bind(ShopProduct product, string slotId, int quantity, bool selected,
            Action<string> onClick)
        {
            CancelIconLoad();
            if (product == null)
            {
                Clear();
                return;
            }

            hasItem = true;
            this.slotId = slotId;
            productId = product.productId;
            this.onClick = onClick;
            icon.sprite = null;
            icon.enabled = false;
            quantityLabel.text = quantity.ToString();
            quantityLabel.enabled = true;
            quantityBadge.SetActive(true);
            button.interactable = true;
            SetSelected(selected);
            iconCancellation = new CancellationTokenSource();
            LoadIconAsync(product, slotId, bindVersion, iconCancellation.Token)
                .Forget(exception => Debug.LogException(exception, this));
        }

        public void Clear()
        {
            CancelIconLoad();
            hasItem = false;
            slotId = null;
            productId = null;
            onClick = null;
            icon.sprite = null;
            icon.enabled = false;
            quantityLabel.text = string.Empty;
            quantityLabel.enabled = false;
            quantityBadge.SetActive(false);
            button.interactable = false;
            SetSelected(false);
        }

        private async UniTask LoadIconAsync(ShopProduct product, string requestedSlotId,
            int version, CancellationToken cancellationToken)
        {
            try
            {
                var sprite = await queries.LoadIconAsync(product, cancellationToken);
                if (cancellationToken.IsCancellationRequested || version != bindVersion ||
                    !hasItem || slotId != requestedSlotId || productId != product.productId) return;
                icon.sprite = sprite;
                icon.enabled = sprite != null;
            }
            catch (OperationCanceledException) { }
        }

        private void CancelIconLoad()
        {
            unchecked { bindVersion++; }
            if (iconCancellation == null) return;
            iconCancellation.Cancel();
            iconCancellation.Dispose();
            iconCancellation = null;
        }

        public void SetSelected(bool selected)
        {
            selectionBorder.SetActive(hasItem && selected);
        }
    }
}

