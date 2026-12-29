using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{

    //主界面
    public sealed class MainView : MonoBehaviour
    {
        [SerializeField] private TMP_Text characterName, health, healthCaption, potionOwned, potionDescription, capacity;
        [SerializeField] private Image healthFill, healthTrack;
        [SerializeField] private Button shopButton, inventoryButton;
        public event Action ShopRequested, InventoryRequested;
        private void Awake()
        { 
            shopButton.onClick.AddListener(OnShop); 
            inventoryButton.onClick.AddListener(OnInventory); 
        }
        private void OnDestroy()
        { 
            shopButton.onClick.RemoveListener(OnShop);
            inventoryButton.onClick.RemoveListener(OnInventory); 
        }
        private void OnShop() 
        {
            ShopRequested?.Invoke(); 
        }
        private void OnInventory() 
        {
            InventoryRequested?.Invoke(); 
        }
        public void Render(PlayerState state, ShopProduct potion)
        {
            characterName.text = "旅行者";
            health.text = state.Character.Health + " <size=36><color=#ADB8C8>/ " + state.Character.MaxHealth + "</color></size>";
            healthCaption.text = state.Character.Health + " / " + state.Character.MaxHealth;
            healthFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                healthTrack.rectTransform.rect.width * state.Character.Health / state.Character.MaxHealth);
            potionOwned.text = "持有 " + (potion == null ? 0 : state.Inventory.GetOwned(potion.productId)) + " 瓶";
            potionDescription.text = potion == null ? "尚未配置生命药水" : "每瓶恢复 " + potion.restoreHealth + " 点生命值";
            capacity.text = "空间 " + state.Inventory.UsedSlots + " / " + state.Inventory.Capacity;
        }
    }
}

