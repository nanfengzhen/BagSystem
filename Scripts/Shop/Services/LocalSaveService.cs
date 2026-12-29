using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BagSystem.Shop
{
    // 本地存档只保存玩家状态；商品配置仍由目录提供。
    public sealed class LocalSaveService
    {
        private const int CurrentVersion = 1;
        private readonly ShopCatalog catalog;
        public string Path { get; }     //供外面获取的路径信息

        public LocalSaveService(string path, ShopCatalog catalog)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("存档路径不能为空。", nameof(path));
            if (catalog == null)
                throw new ArgumentNullException(nameof(catalog), "商品目录不能为空。");
            catalog.Validate();
            Path = System.IO.Path.GetFullPath(path);
            this.catalog = catalog;
        }


        //加载历史的背包状态
        public PlayerState LoadOrCreate(Func<PlayerState> createInitial)
        {
            if (!File.Exists(Path))
            {
                if (createInitial == null)
                    throw new ArgumentNullException(nameof(createInitial), "初始状态工厂不能为空。");

                var initial = createInitial();      //初始化的配置状态函数
                Validate(Capture(initial));
                return initial;     //返回初始化的背包配置
            }

            var data = Read();
            var state = new PlayerState(data.balance, data.capacity, data.health, data.maxHealth);
            var slots = new List<InventorySlot>(data.slots.Length);
            foreach (var slot in data.slots)
                slots.Add(new InventorySlot(slot.slotId, slot.productId, slot.quantity));
            state.Inventory.Commit(slots);
            return state;
        }


        //保存的具体操作
        public void Save(PlayerState state)
        {
            var data = Capture(state);
            Validate(data);

            bool exists = File.Exists(Path);
            // 即使调用方直接保存，也不能用新状态覆盖已有的损坏存档。
            if (exists) Read();

            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            string temporaryPath = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(data, true));   
            if (exists) File.Replace(temporaryPath, Path, null);
            else File.Move(temporaryPath, Path);
        }

        private SaveData Read()
        {
            string json = File.ReadAllText(Path);
            var data = new SaveData();
            try
            {
                // 保留未出现字段的负值哨兵，避免缺少余额或生命值时被当成合法的 0。
                JsonUtility.FromJsonOverwrite(json, data);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException("存档 JSON 格式无效，已保留原文件。", exception);
            }
            Validate(data);
            return data;
        }

        private static SaveData Capture(PlayerState state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state), "玩家状态不能为空。");
            var slots = new SlotData[state.Inventory.Slots.Count];
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = state.Inventory.Slots[i];
                if (slot == null)
                    throw new InvalidDataException("玩家状态含空背包格子，无法保存。");
                slots[i] = new SlotData
                {
                    slotId = slot.SlotId,
                    productId = slot.ProductId,
                    quantity = slot.Quantity
                };
            }
            return new SaveData
            {
                version = CurrentVersion,
                balance = state.Wallet.Balance,
                capacity = state.Inventory.Capacity,
                health = state.Character.Health,
                maxHealth = state.Character.MaxHealth,
                slots = slots
            };
        }

        private void Validate(SaveData data)
        {
            if (data.version != CurrentVersion)
                throw new InvalidDataException("存档版本缺失或不受支持，已保留原文件。");
            if (data.balance < 0 || data.capacity < 1 || data.maxHealth < 1
                || data.health < 0 || data.health > data.maxHealth)
                throw new InvalidDataException("存档的余额、容量或生命值缺失或无效，已保留原文件。");
            if (data.slots == null)
                throw new InvalidDataException("存档缺少背包格子列表，已保留原文件。");
            if (data.slots.Length > data.capacity)
                throw new InvalidDataException("存档格子数量超过背包容量，已保留原文件。");

            var ids = new HashSet<string>();
            foreach (var slot in data.slots)
            {
                if (slot == null || string.IsNullOrWhiteSpace(slot.slotId)
                    || !ids.Add(slot.slotId))
                    throw new InvalidDataException("存档含空格子 ID 或重复格子 ID，已保留原文件。");
                if (string.IsNullOrWhiteSpace(slot.productId))
                    throw new InvalidDataException("存档缺少商品 ID，已保留原文件。");
                var product = catalog.FindProduct(slot.productId);
                if (product == null)
                    throw new InvalidDataException("存档含未知商品 ID：" + slot.productId + "，已保留原文件。");
                if (slot.quantity < 1 || slot.quantity > product.maxStack)
                    throw new InvalidDataException("存档物品数量超出堆叠范围：" + slot.productId + "，已保留原文件。");
            }
        }

        [Serializable]
        private sealed class SaveData
        {
            public int version = -1;
            public long balance = -1;
            public int capacity = -1;
            public int health = -1;
            public int maxHealth = -1;
            public SlotData[] slots;
        }

        [Serializable]
        private sealed class SlotData
        {
            public string slotId;
            public string productId;
            public int quantity;
        }
    }
}
