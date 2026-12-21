using System;

namespace AzulonTask.Economy
{
    /// <summary>The player's coins.</summary>
    public sealed class Wallet
    {
        public Wallet(int coins = 0)
        {
            Coins = Math.Max(0, coins);
        }

        /// <summary>Old and new amount, so views can animate the change.</summary>
        public event Action<int, int> Changed;

        public int Coins { get; private set; }

        public bool CanAfford(int price) => price <= Coins;

        public void Add(int amount)
        {
            if (amount < 0)
                throw new ArgumentOutOfRangeException(nameof(amount), "Use TrySpend to take coins");
            Set(Coins + amount);
        }

        public bool TrySpend(int price)
        {
            if (price < 0)
                throw new ArgumentOutOfRangeException(nameof(price));
            if (!CanAfford(price))
                return false;

            Set(Coins - price);
            return true;
        }

        private void Set(int value)
        {
            var old = Coins;
            Coins = value;
            if (old != value)
                Changed?.Invoke(old, value);
        }
    }
}
