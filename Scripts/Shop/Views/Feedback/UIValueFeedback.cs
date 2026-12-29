using DG.Tweening;
using UnityEngine;

namespace BagSystem.Shop
{
    public sealed class UIValueFeedback : MonoBehaviour
    {
        private Sequence feedback;
        private Vector3 originalScale;
        private bool initialized;

        public void Play()
        {
            if (!initialized)
            {
                originalScale = transform.localScale;
                initialized = true;
            }
            ResetFeedback();
            if (!UIMotion.Enabled || !isActiveAndEnabled) return;
            Sequence owned = DOTween.Sequence().SetUpdate(true);
            feedback = owned;
            owned.Append(transform.DOScale(originalScale * 1.08f, .08f).SetEase(Ease.OutQuad));
            owned.Append(transform.DOScale(originalScale, .16f).SetEase(Ease.OutQuad));
            owned.OnComplete(() => { if (feedback == owned) feedback = null; });
        }

        public void ResetFeedback()
        {
            Sequence owned = feedback;
            feedback = null;
            if (owned != null) owned.Kill(false);
            if (initialized) transform.localScale = originalScale;
        }

        private void OnDisable() { ResetFeedback(); }
        private void OnDestroy() { ResetFeedback(); }
    }
}
