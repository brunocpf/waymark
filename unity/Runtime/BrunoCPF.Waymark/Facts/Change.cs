namespace BrunoCPF.Waymark
{
    /// <summary>One thing that changed. Match on its type.</summary>
    public abstract class Change
    {
        private protected Change()
        {
        }

        /// <summary>
        /// Whether it was already so when the game started or loaded (it came from <see cref="GameFacts.Begin"/>):
        /// show it, but don't celebrate it.
        /// </summary>
        public bool IsInitial { get; internal set; }
    }

    /// <summary>A flag was set for the first time.</summary>
    public sealed class FlagSetChange : Change
    {
        internal FlagSetChange(Flag flag) => Flag = flag;

        public Flag Flag { get; }
    }
}
