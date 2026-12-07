using System;

namespace ArenaSurvival.Combat
{
    /// <summary>Хранит запас патронов одного оружия вне магазина.</summary>
    public sealed class AmmoReserve
    {
        public int Count { get; private set; }
        public int Capacity { get; }

        public AmmoReserve(int startingCount, int capacity)
        {
            Capacity = Math.Max(0, capacity);
            Count = Math.Max(0, Math.Min(startingCount, Capacity));
        }

        public int Add(int requested)
        {
            int added = Math.Max(0, Math.Min(requested, Capacity - Count));
            Count += added;
            return added;
        }

        public int Take(int requested)
        {
            int taken = Math.Max(0, Math.Min(requested, Count));
            Count -= taken;
            return taken;
        }
    }
}
