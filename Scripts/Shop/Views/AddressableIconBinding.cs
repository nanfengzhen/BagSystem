using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    // The owning view calls Clear on disable and Dispose on destruction.
    public sealed class AddressableIconBinding : IDisposable
    {
        private readonly Image image;
        private readonly MonoBehaviour owner;
        private readonly Sprite placeholder;
        private readonly Color originalColor;
        private AddressableIconService service;
        private IconLease lease;
        private CancellationTokenSource cancellation;
        private int bindVersion;
        private string productId, identity;
        private bool disposed;

        public event Action<string> Failed;

        public AddressableIconBinding(Image image, MonoBehaviour owner, Sprite placeholder = null)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            this.image = image;
            this.owner = owner;
            this.placeholder = placeholder;
            originalColor = image.color;
        }

        public void Configure(AddressableIconService service)
        {
            if (disposed) throw new ObjectDisposedException(nameof(AddressableIconBinding));
            if (service == null) throw new ArgumentNullException(nameof(service));
            if (ReferenceEquals(this.service, service)) return;
            Clear();
            this.service = service;
        }

        public void Bind(ShopProduct product, string identity)
        {
            if (disposed) throw new ObjectDisposedException(nameof(AddressableIconBinding));
            Clear();
            if (product == null) return;
            if (service == null) throw new InvalidOperationException("Configure the icon service before binding.");
            productId = product.productId;
            this.identity = identity;
            image.sprite = placeholder;
            image.color = placeholder != null ? originalColor :
                new Color(originalColor.r, originalColor.g, originalColor.b, originalColor.a * 0.25f);
            image.enabled = true;
            cancellation = CancellationTokenSource.CreateLinkedTokenSource(owner.GetCancellationTokenOnDestroy());
            BindAsync(product, productId, identity, bindVersion, cancellation.Token)
                .Forget(exception => Debug.LogException(exception, owner));
        }

        private async UniTask BindAsync(ShopProduct product, string requestedProductId,
            string requestedIdentity, int version, CancellationToken token)
        {
            IconLease acquired = null;
            try
            {
                acquired = await service.AcquireAsync(product.iconReference, token);
                if (!IsCurrent(requestedProductId, requestedIdentity, version, token)) return;
                image.sprite = acquired.Sprite;
                image.color = originalColor;
                image.enabled = true;
                lease = acquired;
                acquired = null;
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                if (IsCurrent(requestedProductId, requestedIdentity, version, token))
                    Failed?.Invoke("图标加载失败，请重试。");
            }
            finally
            {
                // A recycled view never retains a lease acquired by an older binding.
                acquired?.Dispose();
            }
        }

        private bool IsCurrent(string requestedProductId, string requestedIdentity,
            int version, CancellationToken token)
        {
            return !disposed && owner != null && image != null && !token.IsCancellationRequested &&
                version == bindVersion && productId == requestedProductId && identity == requestedIdentity;
        }

        public void Clear()
        {
            unchecked { bindVersion++; }
            productId = null;
            identity = null;
            if (cancellation != null)
            {
                var previous = cancellation;
                cancellation = null;
                previous.Cancel();
                previous.Dispose();
            }
            // Remove the Sprite from the renderer before returning its owning lease.
            if (image != null)
            {
                image.sprite = null;
                image.color = originalColor;
                image.enabled = false;
            }
            var previousLease = lease;
            lease = null;
            previousLease?.Dispose();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Clear();
            service = null;
            Failed = null;
        }
    }
}
