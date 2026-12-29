using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine;
using UnityEngine.UI;

namespace BagSystem.Shop
{
    public sealed class VirtualGridView : MonoBehaviour
    {
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private AssetReferenceGameObject cellPrefabReference;
        private InventoryCellView cellPrefab;
        private sealed class PrefabLoad
        {
            public readonly UniTaskCompletionSource<InventoryCellView> Ready = new UniTaskCompletionSource<InventoryCellView>();
            public readonly List<GameObject> Clones = new List<GameObject>();
            public AsyncOperationHandle<GameObject> Handle;
            public bool HasHandle, Completed, Retired, Released;
        }
        private PrefabLoad prefabLoad;
        public bool IsReady => cellPrefab != null;
        public int PrefabLoadCount { get; private set; }
        public int PrefabReleaseCount { get; private set; }

        public async UniTask EnsureReadyAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Initialize();
            if (prefabLoad == null)
            {
                if (cellPrefabReference == null || !cellPrefabReference.RuntimeKeyIsValid())
                    throw new InvalidOperationException("InventoryCell 缺少 Addressables 引用。");
                prefabLoad = new PrefabLoad();
            }
            var current = prefabLoad;
            if (!current.HasHandle && !current.Completed) LoadPrefabAsync(current).Forget(Debug.LogException);
            var loaded = await current.Ready.Task.AttachExternalCancellation(token);
            token.ThrowIfCancellationRequested();
            if (current.Retired || !ReferenceEquals(prefabLoad, current)) throw new OperationCanceledException();
            cellPrefab = loaded;
        }

        private async UniTask LoadPrefabAsync(PrefabLoad load)
        {
            try
            {
                load.Handle = Addressables.LoadAssetAsync<GameObject>(cellPrefabReference.RuntimeKey);
                load.HasHandle = true;
                PrefabLoadCount++;
                Debug.Log("[InventoryCellPool] load prefab #" + PrefabLoadCount);
                var asset = await load.Handle.ToUniTask(autoReleaseWhenCanceled: false);
                var cell = asset == null ? null : asset.GetComponent<InventoryCellView>();
                if (cell == null) throw new InvalidOperationException("InventoryCell 预制体缺少 InventoryCellView。");
                load.Completed = true;
                if (load.Retired) ReleasePrefabAfterClonesAsync(load).Forget(Debug.LogException);
                else load.Ready.TrySetResult(cell);
            }
            catch (Exception exception)
            {
                load.Completed = true;
                load.Retired = true;
                if (ReferenceEquals(prefabLoad, load)) prefabLoad = null;
                ReleasePrefabAfterClonesAsync(load).Forget(Debug.LogException);
                load.Ready.TrySetException(exception);
            }
        }

        public void ClosePool()
        {
            ItemCount = 0;
            bind = null;
            ReturnAllCells();
            pool.Clear();
            cellPrefab = null;
            var closing = prefabLoad;
            prefabLoad = null;
            if (closing == null) return;
            closing.Retired = true;
            closing.Ready.TrySetCanceled();
            foreach (var clone in closing.Clones) if (clone != null) Destroy(clone);
            if (closing.Completed) ReleasePrefabAfterClonesAsync(closing).Forget(Debug.LogException);
        }

        private async UniTask ReleasePrefabAfterClonesAsync(PrefabLoad load)
        {
            // Destroy is deferred. Keep the prefab alive until every ordinary clone is gone.
            if (!load.Clones.TrueForAll(clone => clone == null))
                await UniTask.WaitUntil(() => load.Clones.TrueForAll(clone => clone == null));
            if (!load.HasHandle || load.Released) return;
            load.Released = true;
            Addressables.Release(load.Handle);
            PrefabReleaseCount++;
            Debug.Log("[InventoryCellPool] clones destroyed; release prefab #" + PrefabReleaseCount);
        }
        [SerializeField, Min(1)] private int columns = 5;
        [SerializeField] private Vector2 cellSize = new Vector2(150f, 150f);
        [SerializeField] private Vector2 spacing = new Vector2(28f, 16f);
        [SerializeField] private float paddingLeft;
        [SerializeField] private float paddingTop;
        [SerializeField, Min(0)] private int bufferRows = 1;

        private readonly Dictionary<int, InventoryCellView> activeCells =
            new Dictionary<int, InventoryCellView>();
        private readonly Stack<InventoryCellView> pool = new Stack<InventoryCellView>();
        private readonly List<int> releasedIndices = new List<int>();
        private RectTransform content;
        private RectTransform viewport;
        private Action<InventoryCellView, int> bind;
        private bool initialized;
        private bool subscribed;
        private bool rendering;
        private int firstRenderedIndex = -1;
        private int lastRenderedIndex = -1;

        public int CreatedCellCount { get; private set; }
        public int ActiveCellCount => activeCells.Count;
        public int ItemCount { get; private set; }
        public float ScrollOffset => content == null ? 0f : content.anchoredPosition.y;

        private void Awake()
        {
            Initialize();
        }

        private void OnEnable()
        {
            Initialize();
            if (!subscribed)
            {
                scrollRect.onValueChanged.AddListener(HandleScroll);
                subscribed = true;
            }
            UpdateContentSize();
            ClampScrollPosition(false);
            RenderVisible(true);
        }

        private void OnDisable()
        {
            Unsubscribe();
            ReturnAllCells();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            ClosePool();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!initialized || !isActiveAndEnabled || rendering) return;
            ClampScrollPosition(false);
            RenderVisible(false);
        }

        private void Initialize()
        {
            if (initialized) return;
            if (scrollRect == null || scrollRect.content == null)
                throw new InvalidOperationException("VirtualGridView requires a ScrollRect and content.");
            if (columns < 1 || cellSize.x <= 0f || cellSize.y <= 0f ||
                cellSize.x + spacing.x <= 0f || cellSize.y + spacing.y <= 0f || bufferRows < 0)
                throw new InvalidOperationException("VirtualGridView has invalid grid dimensions.");

            content = scrollRect.content;
            viewport = scrollRect.viewport != null
                ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            initialized = true;
        }

        public void SetItems(int count, Action<InventoryCellView, int> bind, bool resetScroll = false, float? restoredScrollOffset = null)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (count > 0 && bind == null) throw new ArgumentNullException(nameof(bind));
            Initialize();
            if (count > 0 && cellPrefab == null) throw new InvalidOperationException("Await EnsureReadyAsync before setting inventory items.");
            ItemCount = count;
            this.bind = bind;
            rendering = true;
            try
            {
                UpdateContentSize();
                if (restoredScrollOffset.HasValue)
                    content.anchoredPosition = new Vector2(0f, restoredScrollOffset.Value);
                ClampScrollPosition(resetScroll);
            }
            finally
            {
                rendering = false;
            }
            if (isActiveAndEnabled) RenderVisible(true);
        }

        public void RefreshVisible()
        {
            Initialize();
            if (isActiveAndEnabled) RenderVisible(true);
        }

        private void UpdateContentSize()
        {
            int rows = ItemCount == 0 ? 0 : (ItemCount - 1) / columns + 1;
            float height = rows == 0 ? 0f : paddingTop + rows * cellSize.y + (rows - 1) * spacing.y;
            float width = paddingLeft + columns * cellSize.x + (columns - 1) * spacing.x;
            content.sizeDelta = new Vector2(width, height);
        }

        private void ClampScrollPosition(bool resetScroll)
        {
            float maxY = Mathf.Max(0f, content.rect.height - viewport.rect.height);
            float y = resetScroll ? 0f : Mathf.Clamp(content.anchoredPosition.y, 0f, maxY);
            if (resetScroll || y != content.anchoredPosition.y) scrollRect.StopMovement();
            content.anchoredPosition = new Vector2(0f, y);
        }

        private void HandleScroll(Vector2 position)
        {
            RenderVisible(false);
        }

        private void RenderVisible(bool rebindExisting)
        {
            if (rendering) return;
            if (cellPrefab == null || ItemCount == 0)
            {
                ReturnAllCells();
                return;
            }

            float rowPitch = cellSize.y + spacing.y;
            float top = Mathf.Max(0f, content.anchoredPosition.y);
            int rowCount = (ItemCount - 1) / columns + 1;
            int firstRow = Mathf.Clamp(Mathf.FloorToInt((top - paddingTop) / rowPitch), 0, rowCount - 1);
            int lastRow = Mathf.Clamp(Mathf.CeilToInt((top + viewport.rect.height - paddingTop) / rowPitch) - 1,
                firstRow, rowCount - 1);
            firstRow = Mathf.Max(0, firstRow - bufferRows);
            lastRow = Mathf.Min(rowCount - 1, lastRow + bufferRows);
            int firstIndex = firstRow * columns;
            int lastIndex = Mathf.Min(ItemCount - 1, (lastRow + 1) * columns - 1);
            if (!rebindExisting && firstIndex == firstRenderedIndex && lastIndex == lastRenderedIndex) return;

            rendering = true;
            try
            {
                // 先归还离屏格子，再把它们交给新进入的索引。
                releasedIndices.Clear();
                foreach (var entry in activeCells)
                    if (entry.Key < firstIndex || entry.Key > lastIndex) releasedIndices.Add(entry.Key);
                foreach (int index in releasedIndices)
                {
                    ReturnCell(activeCells[index]);
                    activeCells.Remove(index);
                }

                for (int index = firstIndex; index <= lastIndex; index++)
                {
                    if (activeCells.TryGetValue(index, out var cell))
                    {
                        if (rebindExisting) bind(cell, index);
                        continue;
                    }

                    cell = GetCell();
                    var rect = (RectTransform)cell.transform;
                    rect.anchoredPosition = new Vector2(paddingLeft + (index % columns) * (cellSize.x + spacing.x),
                        -paddingTop - (index / columns) * rowPitch);
                    activeCells.Add(index, cell);
                    bind(cell, index);
                }
                firstRenderedIndex = firstIndex;
                lastRenderedIndex = lastIndex;
            }
            finally
            {
                rendering = false;
            }
        }

        private InventoryCellView GetCell()
        {
            InventoryCellView cell;
            if (pool.Count > 0) cell = pool.Pop();
            else
            {
                cell = Instantiate(cellPrefab, content, false);
                prefabLoad.Clones.Add(cell.gameObject);
                var rect = (RectTransform)cell.transform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = cellSize;
                CreatedCellCount++;
            }
            cell.gameObject.SetActive(true);
            return cell;
        }

        private void ReturnCell(InventoryCellView cell)
        {
            cell.Clear();
            cell.gameObject.SetActive(false);
            pool.Push(cell);
        }

        private void ReturnAllCells()
        {
            foreach (var cell in activeCells.Values) ReturnCell(cell);
            activeCells.Clear();
            firstRenderedIndex = -1;
            lastRenderedIndex = -1;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            if (scrollRect != null) scrollRect.onValueChanged.RemoveListener(HandleScroll);
            subscribed = false;
        }
    }
}
