using System;
using System.Collections.Generic;

namespace BagSystem.Shop
{
    public enum EconomyError
    {
        None, InvalidAmount, BalanceLimit, UnknownProduct, InvalidQuantity,
        InsufficientBalance, InsufficientCapacity, UnknownSlot,
        InsufficientQuantity, NotUsable, FullHealth
    }


    
    public readonly struct EconomyResult
    {
        public EconomyError Error { get; }
        public string Message { get; }
        public bool Succeeded => Error == EconomyError.None;

        
        internal EconomyResult(EconomyError error, string message)
        { 
            Error = error;
            Message = message; 
        }
    }

    // 本地同步业务的唯一提交入口：查询配置 → 校验与计划 → 提交 → 通知一次。
    public sealed class EconomyService
    {
        private readonly ShopCatalog catalog;
        public PlayerState State { get; }
        public event Action StateChanged;   //状态改变

        public EconomyService(ShopCatalog catalog, PlayerState state)
        {
            catalog.Validate();
            this.catalog = catalog;
            State = state;
        }


        //提供充值的具体操作
        public EconomyResult Recharge(int amount)
        {
            if (amount <= 0)
                return new EconomyResult(EconomyError.InvalidAmount, "充值金额必须大于 0。");
            if (State.Wallet.Balance > long.MaxValue - amount)
                return new EconomyResult(EconomyError.BalanceLimit, "余额已达到上限。");

            State.Wallet.Balance += amount;
            StateChanged?.Invoke();
            return new EconomyResult(EconomyError.None, "余额增加 " + amount + " 金币。");
        }

        //提供购买的具体操作
        public EconomyResult Purchase(string productId, int quantity)
        {
            var product = catalog.FindProduct(productId);
            if (product == null)
                return new EconomyResult(EconomyError.UnknownProduct, "商品不存在。");
            if (quantity < 1 || quantity > catalog.MaxQuantity)
                return new EconomyResult(EconomyError.InvalidQuantity, "购买数量必须在 1 到 " + catalog.MaxQuantity + " 之间。");

            long cost = (long)product.unitPrice * quantity;
            if (State.Wallet.Balance < cost)
                return new EconomyResult(EconomyError.InsufficientBalance, "金币不足，请先模拟充值。");

            long remaining = quantity;
            foreach (var slot in State.Inventory.Slots)
                if (slot.ProductId == productId)
                    remaining = Math.Max(0L, remaining - (product.maxStack - slot.Quantity));
            long newSlots = (remaining + product.maxStack - 1L) / product.maxStack;
            if (newSlots > State.Inventory.Capacity - State.Inventory.UsedSlots)
                return new EconomyResult(EconomyError.InsufficientCapacity, "背包容量不足，无法放入本次购买的全部物品。");

            // 先填充同类未满格，再创建新格；计划期间不改动玩家状态。
            var planned = new List<InventorySlot>(State.Inventory.Slots);
            int toAdd = quantity;
            for (int i = 0; i < planned.Count && toAdd > 0; i++)
            {
                var slot = planned[i];
                if (slot.ProductId != productId) continue;
                int added = Math.Min(toAdd, product.maxStack - slot.Quantity);
                if (added == 0) continue;
                planned[i] = new InventorySlot(slot.SlotId, productId, slot.Quantity + added);
                toAdd -= added;
            }
            while (toAdd > 0)
            {
                int added = Math.Min(toAdd, product.maxStack);
                planned.Add(new InventorySlot(Guid.NewGuid().ToString("N"), productId, added));
                toAdd -= added;
            }

            State.Wallet.Balance -= cost;
            State.Inventory.Commit(planned);
            StateChanged?.Invoke();
            return new EconomyResult(EconomyError.None, product.displayName + " × " + quantity
                + " 已放入背包。\n花费 " + cost.ToString("N0") + " 金币。");
        }

        public EconomyResult UseItem(string slotId, int quantity)
        {
            if (quantity < 1)
                return new EconomyResult(EconomyError.InvalidQuantity, "使用数量必须大于 0。");
            int index = -1;
            for (int i = 0; i < State.Inventory.Slots.Count; i++)
                if (State.Inventory.Slots[i].SlotId == slotId) { index = i; break; }
            if (index < 0)
                return new EconomyResult(EconomyError.UnknownSlot, "背包格子不存在。");

            var slot = State.Inventory.Slots[index];
            if (slot.Quantity < quantity)
                return new EconomyResult(EconomyError.InsufficientQuantity, "该格物品数量不足。");
            var product = catalog.FindProduct(slot.ProductId);
            if (product == null)
                return new EconomyResult(EconomyError.UnknownProduct, "物品配置不存在。");
            if (product.useEffect != ItemUseEffect.RestoreHealth)
                return new EconomyResult(EconomyError.NotUsable, "该物品本阶段不可使用。");
            if (State.Character.Health == State.Character.MaxHealth)
                return new EconomyResult(EconomyError.FullHealth, "当前生命值已满，无需使用药水。");

            int health = (int)Math.Min(State.Character.MaxHealth,
                State.Character.Health + (long)product.restoreHealth * quantity);
            var planned = new List<InventorySlot>(State.Inventory.Slots);
            if (quantity == slot.Quantity) planned.RemoveAt(index);
            else planned[index] = new InventorySlot(slot.SlotId, slot.ProductId, slot.Quantity - quantity);
            int restored = health - State.Character.Health;

            State.Inventory.Commit(planned);
            State.Character.Health = health;
            StateChanged?.Invoke();
            return new EconomyResult(EconomyError.None, "使用 " + product.displayName + " × " + quantity
                + "，恢复 " + restored + " 点生命值。\n当前生命值 " + health + " / " + State.Character.MaxHealth);
        }
    }
}
