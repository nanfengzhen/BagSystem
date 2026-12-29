using System;
using DG.Tweening;
using UnityEngine;

namespace BagSystem.Shop
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class UIPanelTransition : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform visualRoot;
        private Sequence transition;
        private Vector3 originalScale;
        private float originalAlpha;
        private bool initialized, inputAllowed = true;
        private int version;
        public bool IsTransitioning { get; private set; }
        public bool IsReady { get; private set; }
        public bool IsClosing { get; private set; }
        public event Action Changed;

        public void SetInputAllowed(bool allowed)
        {
            inputAllowed = allowed;
            if (group != null) group.interactable = IsReady && inputAllowed;
        }

        public void Show()
        {
            Initialize();
            if (IsReady && gameObject.activeInHierarchy) return;
            bool continuing = IsTransitioning && gameObject.activeInHierarchy;
            CancelTransition();
            int operation = version;
            gameObject.SetActive(true);
            if (version != operation) return;
            if (!continuing)
            {
                group.alpha = 0f;
                visualRoot.localScale = originalScale * .96f;
            }
            group.interactable = false;
            group.blocksRaycasts = true;
            IsReady = false;
            IsClosing = false;
            IsTransitioning = true;
            Changed?.Invoke();
            if (version != operation) return;
            if (!UIMotion.Enabled)
            {
                CompleteShow(operation);
                return;
            }

            Sequence owned = DOTween.Sequence().SetUpdate(true);
            transition = owned;
            owned.Append(DOTween.To(() => group.alpha, alpha => group.alpha = alpha, originalAlpha, .22f));
            owned.Join(visualRoot.DOScale(originalScale, .22f).SetEase(Ease.OutCubic));
            owned.OnComplete(() => CompleteShow(operation));
        }

        public void Hide(Action onHidden)
        {
            Initialize();
            if (!isActiveAndEnabled)
            {
                HideImmediate();
                if (!gameObject.activeSelf) onHidden?.Invoke();
                return;
            }
            CancelTransition();
            int operation = version;
            IsReady = false;
            IsClosing = true;
            IsTransitioning = true;
            group.interactable = false;
            group.blocksRaycasts = true;
            Changed?.Invoke();
            if (version != operation) return;
            if (!UIMotion.Enabled)
            {
                CompleteHide(operation, onHidden);
                return;
            }

            Sequence owned = DOTween.Sequence().SetUpdate(true);
            transition = owned;
            owned.Append(DOTween.To(() => group.alpha, alpha => group.alpha = alpha, 0f, .16f));
            owned.Join(visualRoot.DOScale(originalScale * .98f, .16f).SetEase(Ease.InQuad));
            owned.OnComplete(() => CompleteHide(operation, onHidden));
        }

        public void HideImmediate()
        {
            Initialize();
            CancelTransition();
            IsReady = false;
            IsClosing = false;
            RestoreVisuals();
            gameObject.SetActive(false);
            Changed?.Invoke();
        }

        private void Initialize()
        {
            if (initialized) return;
            if (group == null) group = GetComponent<CanvasGroup>();
            if (visualRoot == null) throw new MissingReferenceException(name + ": UIPanelTransition.visualRoot is not assigned.");
            originalAlpha = group.alpha;
            originalScale = visualRoot.localScale;
            initialized = true;
        }

        private void CompleteShow(int operation)
        {
            if (version != operation) return;
            transition = null;
            IsTransitioning = false;
            IsClosing = false;
            IsReady = true;
            group.alpha = originalAlpha;
            visualRoot.localScale = originalScale;
            group.interactable = inputAllowed;
            Changed?.Invoke();
        }

        private void CompleteHide(int operation, Action onHidden)
        {
            if (version != operation) return;
            transition = null;
            IsTransitioning = false;
            IsClosing = false;
            IsReady = false;
            RestoreVisuals();
            gameObject.SetActive(false);
            int completedVersion = version;
            Changed?.Invoke();
            if (version == completedVersion) onHidden?.Invoke();
        }

        private void CancelTransition()
        {
            version++;
            Sequence owned = transition;
            transition = null;
            IsTransitioning = false;
            if (owned != null) owned.Kill(false);
        }

        private void RestoreVisuals()
        {
            if (!initialized) return;
            if (group != null)
            {
                group.alpha = originalAlpha;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
            if (visualRoot != null) visualRoot.localScale = originalScale;
        }

        private void OnDisable()
        {
            CancelTransition();
            IsReady = false;
            IsClosing = false;
            RestoreVisuals();
        }

        private void OnDestroy() { CancelTransition(); }
    }
}
