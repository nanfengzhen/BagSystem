using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    public enum QueryViewState
    {
        Loading,
        Success,
        Empty,
        Failed
    }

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
        [SerializeField] private TMP_Text queryStatus;
        [SerializeField] private Image capacityFill;
        [SerializeField] private Button purchase, recharge, inventoryTab, close;
        [SerializeField] private Button retry;
        private readonly List<ProductCardView> cards = new List<ProductCardView>();
        private QueryViewState queryState = QueryViewState.Loading;
        private AddressableIconService iconLoader;

        public event Action<ShopCategory> CategoryRequested;
        public event Action<string> ProductRequested;       //点击商品后的请求事件
        public event Action<int> QuantityChanged;
        public event Action PurchaseRequested, RechargeRequested, InventoryRequested, CloseRequested;
        public event Action RetryRequested;


        //提供对外引用
        public QuantitySelectorView Quantity => quantity;
        public ConfirmDialogView Dialog => dialog;
        public ProductDetailView Detail => detail;
        public float ScrollOffset => content.anchoredPosition.y;

        private void Awake()
        {
            cards.AddRange(content.GetComponentsInChildren<ProductCardView>(true));
            if (iconLoader != null)
                foreach (var card in cards) ConfigureCard(card);
            foreach (var category in categories) category.Clicked += OnCategory;
            quantity.Changed += OnQuantity;     //注册数量修改事件
            purchase.onClick.AddListener(OnPurchase); 
            recharge.onClick.AddListener(OnRecharge);
            inventoryTab.onClick.AddListener(OnInventory); 
            close.onClick.AddListener(OnClose);
            if (retry != null) retry.onClick.AddListener(OnRetry);
        }
        private void OnDestroy()
        {
            if (detail != null) detail.IconFailed -= OnIconFailed;
            foreach (var card in cards) if (card != null) card.IconFailed -= OnIconFailed;
            foreach (var category in categories) if (category != null) category.Clicked -= OnCategory;
            if (quantity != null) quantity.Changed -= OnQuantity;
            if (purchase != null) purchase.onClick.RemoveListener(OnPurchase);
            if (recharge != null) recharge.onClick.RemoveListener(OnRecharge);
            if (inventoryTab != null) inventoryTab.onClick.RemoveListener(OnInventory);
            if (close != null) close.onClick.RemoveListener(OnClose);
            if (retry != null) retry.onClick.RemoveListener(OnRetry);
        }

        public void ConfigureIconLoader(AddressableIconService loader)
        {
            iconLoader = loader;
            detail.ConfigureIconLoader(loader);
            detail.IconFailed -= OnIconFailed;
            detail.IconFailed += OnIconFailed;
            foreach (var card in cards) ConfigureCard(card);
        }

        private void ConfigureCard(ProductCardView card)
        {
            card.ConfigureIconLoader(iconLoader);
            card.IconFailed -= OnIconFailed;
            card.IconFailed += OnIconFailed;
        }

        private void OnIconFailed(string message)
        {
            if (queryState != QueryViewState.Success) return;
            if (queryStatus != null)
            {
                queryStatus.text = message;
                queryStatus.gameObject.SetActive(true);
            }
            if (retry != null)
            {
                retry.gameObject.SetActive(true);
                retry.interactable = true;
            }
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

        //负责转达打开充值具体业务
        private void OnRecharge() 
        {
            RechargeRequested?.Invoke(); 
        }

        //负责转达打开背包
        private void OnInventory() { InventoryRequested?.Invoke(); }
        private void OnRetry() { RetryRequested?.Invoke(); }
        private void OnClose() 
        {
            CloseRequested?.Invoke(); 
        }

        //接收到商品点击请求事件，触发 ProductRequested事件，完成具体点击商品操作
        private void OnProduct(string id) 
        {
            ProductRequested?.Invoke(id); 
        }    

        public void RenderQueryState(QueryViewState state, string message)
        {
            queryState = state;
            if (queryStatus != null)
            {
                queryStatus.text = message;
                queryStatus.gameObject.SetActive(state != QueryViewState.Success || !string.IsNullOrEmpty(message));
            }
            if (retry != null)
            {
                retry.gameObject.SetActive(state == QueryViewState.Failed);
                retry.interactable = state == QueryViewState.Failed;
            }
            if (state == QueryViewState.Success) return;
            foreach (var card in cards)
            {
                card.Clicked -= OnProduct;
                card.Clear();
                card.gameObject.SetActive(false);
            }
            productCount.text = "0 件商品  ·  默认排序";
            RenderTotal(0, false);
        }

        
        //提供渲染商品的方法
        public void RenderProducts(IReadOnlyList<ShopProduct> products, ShopCategory selected, bool resetScroll = true, float? restoredScrollOffset = null)
        {
            // 按商品卡样式保留实例；分类切换只归还和重新绑定。
            foreach (var card in cards)
            { card.Clicked -= OnProduct; card.Clear(); card.gameObject.SetActive(false); }
            for (int i = 0; i < products.Count; i++)
            {
                if (i >= cards.Count) cards.Add(Instantiate(cardPrefab, content, false));
                var card = cards[i];
                var product = products[i];
                card.name = "Product_" + product.productId;
                ConfigureCard(card);
                card.gameObject.SetActive(queryState == QueryViewState.Success);
                card.Bind(product);
                card.Clicked += OnProduct;
            }
            foreach (var category in categories) category.SetSelected(category.Category == selected);
            productCount.text = products.Count + " 件商品  ·  默认排序";
            var scroll = content.GetComponentInParent<ScrollRect>();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            if (scroll != null)
            {
                if (resetScroll) scroll.verticalNormalizedPosition = 1f;
                else if (restoredScrollOffset.HasValue)
                {
                    float maxY = Mathf.Max(0f, content.rect.height - scroll.viewport.rect.height);
                    content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(restoredScrollOffset.Value, 0f, maxY));
                }
            }
        }


        //提供渲染选中的商品的方法
        public void RenderSelection(string id, bool animate = true)
        { foreach (var card in cards) card.SetSelected(card.name == "Product_" + id, animate); }

        //提供渲染玩家运行时数据的方法
        public void RenderStatus(long currentBalance, int usedSlots, int totalCapacity)
        {
            balance.text = currentBalance.ToString("N0");
            capacity.text = usedSlots + " / " + totalCapacity;
            capacityFill.fillAmount = (float)usedSlots / totalCapacity;
            previewStatus.text = "余额 / 持有量 / 容量实时更新";
        }

        //提供渲染UI的方法
        public void RenderTotal(long total, bool enabled)
        { 
            enabled = enabled && queryState == QueryViewState.Success;
            purchase.interactable = enabled; 
            purchaseLabel.text = enabled ? "购买  /  " + total.ToString("N0") 
                + " 金币" : "请选择商品"; quantity.SetInteractable(enabled); 
        }
    }
}

