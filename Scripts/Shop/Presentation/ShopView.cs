using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    public sealed class ShopView : MonoBehaviour        //视图层，负责渲染UI相关事宜，不负责处理用户数据
    {
        [SerializeField] private RectTransform content;

        //与下属view同生共死
        [SerializeField] private ProductCardView cardPrefab;
        [SerializeField] private ProductDetailView detail;
        [SerializeField] private CategoryButtonView[] categories;
        [SerializeField] private QuantitySelectorView quantity;
        [SerializeField] private ConfirmDialogView dialog;

        [SerializeField] private TMP_Text balance, capacity, productCount, purchaseLabel, previewStatus;
        [SerializeField] private Image capacityFill;
        [SerializeField] private Button purchase, recharge, inventoryTab, close;
        private readonly List<ProductCardView> cards = new List<ProductCardView>();

        public event Action<ShopCategory> CategoryRequested;
        public event Action<string> ProductRequested;       //点击商品后的请求事件
        public event Action<int> QuantityChanged;
        public event Action PurchaseRequested, RechargeRequested, InventoryRequested, CloseRequested;
        public QuantitySelectorView Quantity => quantity;
        public ConfirmDialogView Dialog => dialog;
        public ProductDetailView Detail => detail;

        private void Awake()
        {
            cards.AddRange(content.GetComponentsInChildren<ProductCardView>(true));
            foreach (var category in categories) category.Clicked += OnCategory;
            quantity.Changed += OnQuantity;     //注册数量修改事件
            purchase.onClick.AddListener(OnPurchase); 
            recharge.onClick.AddListener(OnRecharge);
            inventoryTab.onClick.AddListener(OnInventory); 
            close.onClick.AddListener(OnClose);
        }
        private void OnDestroy()
        {
            foreach (var category in categories) if (category != null) category.Clicked -= OnCategory;
            if (quantity != null) quantity.Changed -= OnQuantity;
            if (purchase != null) purchase.onClick.RemoveListener(OnPurchase);
            if (recharge != null) recharge.onClick.RemoveListener(OnRecharge);
            if (inventoryTab != null) inventoryTab.onClick.RemoveListener(OnInventory);
            if (close != null) close.onClick.RemoveListener(OnClose);
        }

        //负责目录切换
        private void OnCategory(ShopCategory value) 
        {
            CategoryRequested?.Invoke(value); 
        }


        //负责数量切换
        private void OnQuantity(int value) 
        {
            QuantityChanged?.Invoke(value); 
        }

        //负责转达购买
        private void OnPurchase() 
        {
            PurchaseRequested?.Invoke(); 
        }

        //负责转达打开充值
        private void OnRecharge() 
        {
            RechargeRequested?.Invoke(); 
        }

        //负责转达打开背包
        private void OnInventory() { InventoryRequested?.Invoke(); }
        private void OnClose() 
        {
            CloseRequested?.Invoke(); 
        }

        //接收到商品点击请求事件，触发 ProductRequested事件，完成具体点击商品操作
        private void OnProduct(string id) 
        {
            ProductRequested?.Invoke(id); 
        }    

        
        //渲染商品
        public void RenderProducts(IReadOnlyList<ShopProduct> products, ShopCategory selected)
        {
            //更新卡片
            foreach (var card in cards)
            { card.Clicked -= OnProduct; card.gameObject.SetActive(false); Destroy(card.gameObject); }
            cards.Clear();

            //更新对应卡片商品
            foreach (var product in products)
            {
                var card = Instantiate(cardPrefab, content, false);
                card.name = "Product_" + product.productId; card.gameObject.SetActive(true);
                card.Bind(product); 
                card.Clicked += OnProduct;  //绑定对应的接收请求事件具体要做什么
                cards.Add(card);
            }
            foreach (var category in categories) category.SetSelected(category.Category == selected);
            productCount.text = products.Count + " 件商品  ·  默认排序";
            var scroll = content.GetComponentInParent<ScrollRect>();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }


        //渲染选中的商品
        public void RenderSelection(string id)
        { foreach (var card in cards) card.SetSelected(card.name == "Product_" + id); }

        //渲染预览数据
        public void RenderPreviewStatus(ShopCatalog data)
        {
            balance.text = data.PreviewBalance.ToString("N0");
            capacity.text = data.PreviewUsedSlots + " / " + data.PreviewCapacity;
            capacityFill.fillAmount = (float)data.PreviewUsedSlots / data.PreviewCapacity;
            previewStatus.text = "UI PREVIEW  ·  余额 / 持有量 / 容量均为预览数据";
        }

        //渲染UI
        public void RenderTotal(long total, bool enabled)
        { 
            purchase.interactable = enabled; 
            purchaseLabel.text = enabled ? "购买  /  " + total.ToString("N0") 
                + " 金币" : "请选择商品"; quantity.SetInteractable(enabled); 
        }
    }
}
