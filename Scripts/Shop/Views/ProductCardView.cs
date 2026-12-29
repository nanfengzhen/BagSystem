using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    public sealed class ProductCardView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title, type, price;
        [SerializeField] private GameObject selectionBorder, selectedTag;
        [SerializeField] private UISelectionFeedback selectionFeedback;
        private string productId;
        private AddressableIconBinding iconBinding;
        public event Action<string> Clicked;
        public event Action<string> IconFailed;

        //初始化按钮
        private void Awake() 
        { 
            button.onClick.AddListener(HandleClick); 
        }
        private void OnDestroy() 
        { 
            ResetFeedback();
            iconBinding?.Dispose();
            if (button != null) button.onClick.RemoveListener(HandleClick); 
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

        //点击按钮，触发对应的点击事件
        private void HandleClick() 
        { 
            Clicked?.Invoke(productId);
        }

        //更新对应的商品信息
        public void Bind(ShopProduct p)
        {
            if (productId != p.productId) ResetFeedback();
            productId = p.productId;
            EnsureIconBinding().Bind(p, p.productId);
            title.text = p.displayName;
            type.text = p.typeLabel;
            type.color = p.typeColor;
            price.text = p.unitPrice.ToString("N0");
        }
        public void Clear()
        {
            ResetFeedback();
            Clicked = null; productId = null; EnsureIconBinding().Clear();
            title.text = type.text = price.text = string.Empty;
        }
        public void SetSelected(bool selected, bool animate = true)
        { 
            selectionFeedback.SetSelected(selected, animate);
            selectedTag.SetActive(selected); 
        }

        private void ResetFeedback()
        {
            selectionFeedback.ResetFeedback();
            selectedTag.SetActive(false);
            if (button is UIButtonFeedback feedback) feedback.ResetFeedback();
        }
    }
}
