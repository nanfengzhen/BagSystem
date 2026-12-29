using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    public sealed class InventoryView : MonoBehaviour
    {
        [SerializeField] private CategoryButtonView[] categories;
        [SerializeField] private TMP_Text[] categoryCounts;
        [SerializeField] private TMP_Text heading, capacity, remaining, itemName, itemType, description, owned, useLabel;
        [SerializeField] private TMP_Text queryStatus;
        [SerializeField] private Image capacityFill, icon;
        [SerializeField] private Button use;
        [SerializeField] private Button retry;
        [SerializeField] private QuantitySelectorView quantity;
        [SerializeField] private VirtualGridView grid;
        private QueryViewState queryState = QueryViewState.Loading;
        public QuantitySelectorView Quantity => quantity;
        public VirtualGridView Grid => grid;
        public event Action<ShopCategory> CategoryRequested;
        public event Action UseRequested;
        public event Action RetryRequested;
        private void Awake()
        {
            foreach (var category in categories) category.Clicked += Category;
            use.onClick.AddListener(Use);
            if (retry != null) retry.onClick.AddListener(Retry);
        }
        private void OnDestroy()
        {
            foreach (var category in categories) category.Clicked -= Category;
            use.onClick.RemoveListener(Use);
            if (retry != null) retry.onClick.RemoveListener(Retry);
        }
        private void Category(ShopCategory category) { CategoryRequested?.Invoke(category); }
        private void Use() { UseRequested?.Invoke(); }
        private void Retry() { RetryRequested?.Invoke(); }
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
            if (state != QueryViewState.Success)
            {
                use.interactable = false;
                quantity.SetInteractable(false);
            }
        }
        public void RenderStatus(PlayerState state, ShopCatalog catalog, ShopCategory selected)
        {
            int[] counts = new int[4];
            foreach (var slot in state.Inventory.Slots)
            { counts[0]++; counts[(int)catalog.FindProduct(slot.ProductId).category]++; }
            for (int i = 0; i < categories.Length; i++)
            { categories[i].SetSelected(categories[i].Category == selected); categoryCounts[i].text = counts[i].ToString(); }
            capacity.text = state.Inventory.UsedSlots + " <size=30><color=#ADB8C8>/ " + state.Inventory.Capacity + "</color></size>";
            remaining.text = "剩余 " + (state.Inventory.Capacity - state.Inventory.UsedSlots) + " 格";
            capacityFill.fillAmount = (float)state.Inventory.UsedSlots / state.Inventory.Capacity;
            heading.text = selected == ShopCategory.All ? "全部物品" : selected == ShopCategory.Consumable ? "消耗品" : selected == ShopCategory.Equipment ? "武器装备" : "材料道具";
        }
        public void RenderDetail(ShopProduct product, InventorySlot slot)
        {
            bool exists = queryState == QueryViewState.Success && product != null && slot != null;
            icon.enabled = exists;
            icon.sprite = exists ? product.icon : null;
            itemName.text = exists ? product.displayName : "背包空空如也";
            itemType.text = exists ? product.typeLabel : "前往商城准备旅途补给";
            description.text = exists ? product.description : "购买的物品会出现在这里。\n选择物品可查看详情。";
            owned.text = exists ? slot.Quantity.ToString() : "0";
            bool usable = exists && product.useEffect == ItemUseEffect.RestoreHealth;
            if (exists) quantity.SetRange(1, slot.Quantity);
            quantity.SetInteractable(usable);
            use.interactable = usable;
            useLabel.text = !exists ? "请选择物品" : usable ? "使用物品" : "此物品不可使用";
        }
    }
}
