using DG.Tweening;
using UnityEngine;

namespace BagSystem.Shop
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class UISelectionFeedback : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        private Tween alphaTween;
        private bool initialized, isSelected;
        public int PlayCount { get; private set; }

        public void SetSelected(bool selected, bool animate = true)
        {
            Initialize();
            if (isSelected == selected)
            {
                if (!animate || !UIMotion.Enabled)
                {
                    KillTween();
                    group.alpha = selected ? 1f : 0f;
                }
                return;
            }
            isSelected = selected;
            KillTween();
            float target = selected ? 1f : 0f;
            if (!animate || !UIMotion.Enabled || !isActiveAndEnabled)
            {
                group.alpha = target;
                return;
            }
            if (selected) PlayCount++;
            Tween owned = DOTween.To(() => group.alpha, alpha => group.alpha = alpha, target, .14f)
                .SetEase(Ease.OutQuad).SetUpdate(true);
            alphaTween = owned;
            owned.OnComplete(() => { if (alphaTween == owned) alphaTween = null; });
        }

        public void ResetFeedback()
        {
            Initialize();
            KillTween();
            isSelected = false;
            group.alpha = 0f;
        }

        private void Initialize()
        {
            if (initialized) return;
            if (group == null) group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            initialized = true;
        }

        private void KillTween()
        {
            Tween owned = alphaTween;
            alphaTween = null;
            if (owned != null) owned.Kill(false);
        }

        private void OnDisable() { ResetFeedback(); }
        private void OnDestroy() { KillTween(); }
    }
}
