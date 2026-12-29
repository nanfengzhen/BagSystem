using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    public sealed class UIButtonFeedback : Button
    {
        [SerializeField] private RectTransform visualRoot;
        private Vector3 originalScale;
        private bool initialized, pointerPressed, pressedOutside;
        private Tween scaleTween;

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            if (visualRoot == null) return;
            if (!initialized)
            {
                originalScale = visualRoot.localScale;
                initialized = true;
            }

            KillTween();
            float scale = 1f;
            if (state == SelectionState.Disabled)
            {
                pointerPressed = false;
                pressedOutside = false;
                instant = true;
            }
            else if (!pressedOutside)
            {
                if (state == SelectionState.Pressed) scale = .97f;
                else if (state == SelectionState.Highlighted || state == SelectionState.Selected) scale = 1.03f;
            }

            Vector3 target = originalScale * scale;
            if (instant || !Application.isPlaying || !UIMotion.Enabled || !isActiveAndEnabled)
            {
                visualRoot.localScale = UIMotion.Enabled && isActiveAndEnabled ? target : originalScale;
                return;
            }
            Tween owned = visualRoot.DOScale(target, .1f).SetEase(Ease.OutQuad).SetUpdate(true);
            scaleTween = owned;
            owned.OnComplete(() => { if (scaleTween == owned) scaleTween = null; });
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && IsActive() && IsInteractable())
            {
                pointerPressed = true;
                pressedOutside = false;
            }
            base.OnPointerDown(eventData);
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) pointerPressed = false;
            base.OnPointerUp(eventData);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            pressedOutside = false;
            base.OnPointerEnter(eventData);
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            if (pointerPressed) pressedOutside = true;
            base.OnPointerExit(eventData);
            DoStateTransition(currentSelectionState, false);
        }

        protected override void InstantClearState()
        {
            base.InstantClearState();
            ResetFeedback();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ResetFeedback();
        }

        protected override void OnDestroy()
        {
            ResetFeedback();
            base.OnDestroy();
        }

        public void ResetFeedback()
        {
            KillTween();
            pointerPressed = false;
            pressedOutside = false;
            if (initialized && visualRoot != null) visualRoot.localScale = originalScale;
        }

        private void KillTween()
        {
            Tween owned = scaleTween;
            scaleTween = null;
            if (owned != null) owned.Kill(false);
        }
    }
}
