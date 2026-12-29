using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    public sealed class ProductDetailView : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title, type, description, unitPrice, owned;
        private AddressableIconBinding iconBinding;
        public event Action<string> IconFailed;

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
        private void OnDisable() { iconBinding?.Clear(); }
        private void OnDestroy() { iconBinding?.Dispose(); }

        public void Render(ShopProduct p, long ownedQuantity)
        {
            EnsureIconBinding().Bind(p, p.productId);
            title.text = p.displayName; type.text = p.typeLabel;
            description.text = p.description;
            unitPrice.text = "单价  " + p.unitPrice.ToString("N0") + " 金币";
            owned.text = "已拥有  " + ownedQuantity;
        }
        public void Clear()
        {
            EnsureIconBinding().Clear(); title.text = "请选择商品";
            type.text = description.text = unitPrice.text = owned.text = string.Empty;
        }
    }
}
