using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace BagSystem.Shop
{
    public sealed class IconLease : IDisposable
    {
        private Action release;
        public Sprite Sprite { get; private set; }

        internal IconLease(Sprite sprite, Action release)
        {
            Sprite = sprite;
            this.release = release;
        }

        public void Dispose()
        {
            var returnLease = release;
            release = null;
            Sprite = null;
            returnLease?.Invoke();
        }
    }

    // Call the service and dispose its leases on the Unity main thread.
    public sealed class AddressableIconService : IDisposable
    {
        private sealed class Session
        {
            public readonly Dictionary<object, Entry> Entries = new Dictionary<object, Entry>();
            public bool IsOpen = true;
        }

        private sealed class Entry
        {
            public readonly Session Session;
            public readonly object Key;
            // This completion source supports multiple simultaneous awaiters.
            public readonly UniTaskCompletionSource<Sprite> Completion = new UniTaskCompletionSource<Sprite>();
            public AsyncOperationHandle<Sprite> Handle;
            public bool HasHandle, Completed, Retired, Released;
            public int LeaseCount;

            public Entry(Session session, object key)
            {
                Session = session;
                Key = key;
            }
        }

        private Session session;
        private bool disposed;
        public bool IsSessionOpen => session != null;
        public int CachedCount => session == null ? 0 : session.Entries.Count;
        public int ActiveLeaseCount { get; private set; }
        public int PendingCount { get; private set; }
        public int LoadCount { get; private set; }
        public int ReleaseCount { get; private set; }

        public void OpenSession()
        {
            if (disposed) throw new ObjectDisposedException(nameof(AddressableIconService));
            if (session == null) session = new Session();
        }

        public void CloseSession()
        {
            var closing = session;
            if (closing == null) return;
            session = null;
            closing.IsOpen = false;
            var entries = new List<Entry>(closing.Entries.Values);
            closing.Entries.Clear();
            foreach (var entry in entries)
            {
                entry.Retired = true;
                entry.Completion.TrySetCanceled();
                ReleaseIfUnused(entry);
            }
        }

        public async UniTask<IconLease> AcquireAsync(AssetReferenceSprite reference, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (disposed) throw new ObjectDisposedException(nameof(AddressableIconService));
            var requestedSession = session;
            if (requestedSession == null) throw new InvalidOperationException("Icon session is closed.");
            if (reference == null || !reference.RuntimeKeyIsValid())
                throw new ArgumentException("A valid sprite address is required.", nameof(reference));

            // RuntimeKey includes the subobject name. Do not reduce this to AssetGUID.
            object key = reference.RuntimeKey;
            if (!requestedSession.Entries.TryGetValue(key, out var entry))
            {
                entry = new Entry(requestedSession, key);
                requestedSession.Entries.Add(key, entry);
                LoadAsync(entry).Forget();
            }

            // Cancel only this waiter; the shared Addressables operation keeps running.
            var sprite = await entry.Completion.Task.AttachExternalCancellation(token);
            token.ThrowIfCancellationRequested();
            if (!requestedSession.IsOpen || !ReferenceEquals(session, requestedSession) || entry.Retired)
                throw new OperationCanceledException("Icon session was closed.");

            entry.LeaseCount++;
            ActiveLeaseCount++;
            Trace("lease + " + key + " active=" + ActiveLeaseCount);
            return new IconLease(sprite, () => ReturnLease(entry));
        }

        private async UniTask LoadAsync(Entry entry)
        {
            Sprite sprite = null;
            Exception error = null;
            try
            {
                entry.Handle = Addressables.LoadAssetAsync<Sprite>(entry.Key);
                entry.HasHandle = true;
                LoadCount++;
                PendingCount++;
                Trace("load " + entry.Key + " loads=" + LoadCount);
                // The service owns the handle. Cancellation must never release it in the adapter.
                sprite = await entry.Handle.ToUniTask(autoReleaseWhenCanceled: false);
                if (sprite == null) throw new InvalidOperationException("Loaded icon is null: " + entry.Key);
            }
            catch (Exception exception)
            {
                error = exception;
            }

            entry.Completed = true;
            if (entry.HasHandle) PendingCount--;
            if (error != null)
            {
                if (entry.Session.Entries.TryGetValue(entry.Key, out var cached) && ReferenceEquals(cached, entry))
                    entry.Session.Entries.Remove(entry.Key);
                entry.Retired = true;
                ReleaseIfUnused(entry);
                entry.Completion.TrySetException(error);
                return;
            }

            if (!entry.Session.IsOpen)
            {
                entry.Retired = true;
                ReleaseIfUnused(entry);
                entry.Completion.TrySetCanceled();
                return;
            }
            entry.Completion.TrySetResult(sprite);
        }

        private void ReturnLease(Entry entry)
        {
            entry.LeaseCount--;
            ActiveLeaseCount--;
            Trace("lease - " + entry.Key + " active=" + ActiveLeaseCount);
            ReleaseIfUnused(entry);
        }

        private void ReleaseIfUnused(Entry entry)
        {
            if (!entry.Retired || !entry.Completed || entry.LeaseCount != 0 ||
                !entry.HasHandle || entry.Released) return;
            entry.Released = true;
            Addressables.Release(entry.Handle);
            ReleaseCount++;
            Trace("release " + entry.Key + " releases=" + ReleaseCount);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CloseSession();
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private static void Trace(string message)
        {
            Debug.Log("[AddressableIcons] " + message);
        }
    }
}
