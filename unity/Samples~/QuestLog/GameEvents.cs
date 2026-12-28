namespace BrunoCPF.Waymark.Samples.QuestLog
{
    // What can happen in this game. Any class will do: Waymark never needs to know them.

    public sealed class Talked
    {
        public Talked(string who) => Who = who;

        public string Who { get; }
    }

    public sealed class Defeated
    {
        public Defeated(string enemy) => Enemy = enemy;

        public string Enemy { get; }
    }

    public sealed class Found
    {
        public Found(string item) => Item = item;

        public string Item { get; }
    }
}
