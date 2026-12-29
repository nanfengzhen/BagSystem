using System;
using System.Collections.Generic;

namespace BagSystem.Shop
{
    // 静态配置之外的共享内存状态。界面开关不会重新创建它。
    public sealed class PlayerState
    {
        public WalletState Wallet { get; }
        public InventoryState Inventory { get; }
        public CharacterState Character { get; }

        public PlayerState(long balance, int capacity, int health, int maxHealth)
        {
            if (balance < 0) throw new ArgumentOutOfRangeException(nameof(balance));
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (maxHealth < 1 || health < 0 || health > maxHealth)
                throw new ArgumentOutOfRangeException(nameof(health));
            Wallet = new WalletState(balance);
            Inventory = new InventoryState(capacity);
            Character = new CharacterState(health, maxHealth);
        }
    }


    //钱包状态
    public sealed class WalletState
    {
        public long Balance { get; internal set; }
        internal WalletState(long balance) { Balance = balance; }
    }


    //角色生命值状态
    public sealed class CharacterState
    {
        public int Health { get; internal set; }
        public int MaxHealth { get; }
        internal CharacterState(int health, int maxHealth)
        { Health = health; MaxHealth = maxHealth; }
    }

    //背包一个格子的物体格式

    public sealed class InventorySlot
    {
        public string SlotId { get; }
        public string ProductId { get; }
        public int Quantity { get; }

        internal InventorySlot(string slotId, string productId, int quantity)
        { SlotId = slotId; ProductId = productId; Quantity = quantity; }
    }

    //背包状态

    public sealed class InventoryState
    {
        private IReadOnlyList<InventorySlot> slots = new List<InventorySlot>().AsReadOnly();    //创建一个空的背包，只能读，不能修改
        public IReadOnlyList<InventorySlot> Slots => slots;
        public int Capacity { get; }
        public int UsedSlots => slots.Count;

        internal InventoryState(int capacity) { Capacity = capacity; }


        //计算拥有多少瓶药水
        public long GetOwned(string productId)
        {
            long total = 0;
            foreach (var slot in slots)
                if (slot.ProductId == productId) total += slot.Quantity;
            return total;
        }

        // 业务层先完成计划，再一次替换格子列表；旧格子对象保持只读。
        internal void Commit(List<InventorySlot> plannedSlots)
        { slots = plannedSlots.AsReadOnly(); }
    }
}
