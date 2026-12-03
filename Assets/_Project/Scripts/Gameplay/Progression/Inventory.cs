using System;

namespace DestroyAMountain.Gameplay
{
    /// <summary>Resources held per material id. Amounts are doubles: yields are fractional and late-game counts huge.</summary>
    public sealed class Inventory
    {
        private readonly double[] _amounts = new double[256];

        public event Action Changed;

        public double Get(byte material) => _amounts[material];

        public void Add(byte material, double amount)
        {
            if (material == 0 || !(amount > 0) || double.IsInfinity(amount)) return;
            _amounts[material] += amount;
            Changed?.Invoke();
        }

        /// <summary>Removes up to <paramref name="amount"/>; returns what was actually taken.</summary>
        public double Take(byte material, double amount)
        {
            if (!(amount > 0)) return 0;
            double taken = Math.Min(amount, _amounts[material]);
            _amounts[material] -= taken;
            if (taken > 0) Changed?.Invoke();
            return taken;
        }

        public double TakeAll(byte material) => Take(material, _amounts[material]);

        public bool IsEmpty
        {
            get
            {
                for (int i = 1; i < _amounts.Length; i++) if (_amounts[i] > 0) return false;
                return true;
            }
        }

        public void Clear()
        {
            Array.Clear(_amounts, 0, _amounts.Length);
            Changed?.Invoke();
        }

        internal void Set(byte material, double amount) => _amounts[material] = Math.Max(0, amount);
    }
}
