namespace BrunoCPF.Waymark.Samples.UnlocksAndMilestones
{
    /// <summary>The game's own state. Conditions can read it directly.</summary>
    public sealed class Miner
    {
        public const int MostEnergy = 10;

        public int Energy = MostEnergy;
        public int Ore;
        public int Coins;
    }

    public sealed class Dug
    {
        public Dug(int ore) => Ore = ore;

        public int Ore { get; }
    }

    public sealed class Sold
    {
        public Sold(int coins) => Coins = coins;

        public int Coins { get; }
    }

    /// <summary>A milestone's reward.</summary>
    public sealed class Coins
    {
        public Coins(int amount) => Amount = amount;

        public int Amount { get; }
    }
}
