using System;
using DG.Tweening;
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
        [SerializeField] private UIValueFeedback healthFeedback;
        [SerializeField] private Button shopButton, inventoryButton;
        private Tween healthTween;
        private float targetHealthWidth;
        private bool hasHealthTarget;
        private bool firstHealthRender = true;
        public event Action ShopRequested, InventoryRequested;
        private void Awake()
        { 
            shopButton.onClick.AddListener(OnShop); 
            inventoryButton.onClick.AddListener(OnInventory); 
        }
        private void OnDisable()
        {
            ResetHealthFeedback();
        }
        private void OnDestroy()
        { 
            ResetHealthFeedback();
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
            RenderHealthWidth(healthTrack.rectTransform.rect.width * state.Character.Health / state.Character.MaxHealth);
            potionOwned.text = "持有 " + (potion == null ? 0 : state.Inventory.GetOwned(potion.productId)) + " 瓶";
            potionDescription.text = potion == null ? "尚未配置生命药水" : "每瓶恢复 " + potion.restoreHealth + " 点生命值";
            capacity.text = "空间 " + state.Inventory.UsedSlots + " / " + state.Inventory.Capacity;
        }

        public void PlayUseFeedback()
        {
            if (isActiveAndEnabled) healthFeedback.Play();
        }

        private void RenderHealthWidth(float width)
        {
            var targetChanged = !Mathf.Approximately(targetHealthWidth, width);
            targetHealthWidth = width;
            hasHealthTarget = true;
            if (firstHealthRender || !isActiveAndEnabled || !UIMotion.Enabled)
            {
                SnapHealthToTarget();
                firstHealthRender = !isActiveAndEnabled;
                return;
            }
            if (!targetChanged) return;

            StopHealthTween();
            healthTween = DOTween.To(() => healthFill.rectTransform.rect.width, SetHealthWidth, width, 0.25f)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .OnUpdate(() =>
                {
                    if (!UIMotion.Enabled) SnapHealthToTarget();
                })
                .OnComplete(() => healthTween = null);
        }

        private void SetHealthWidth(float width)
        {
            healthFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        private void StopHealthTween()
        {
            healthTween?.Kill();
            healthTween = null;
        }

        private void SnapHealthToTarget()
        {
            StopHealthTween();
            if (hasHealthTarget) SetHealthWidth(targetHealthWidth);
        }

        private void ResetHealthFeedback()
        {
            SnapHealthToTarget();
            healthFeedback.ResetFeedback();
            firstHealthRender = true;
        }
    }
}
