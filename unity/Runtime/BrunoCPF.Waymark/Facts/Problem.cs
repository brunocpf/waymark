namespace BrunoCPF.Waymark
{
    /// <summary>Something wrong in the content, or in how a save fits it.</summary>
    public sealed class Problem
    {
        /// <param name="owner">The id of what has the problem.</param>
        /// <param name="message">What's wrong, for whoever fixes the content.</param>
        public Problem(string owner, string message)
        {
            Owner = owner ?? throw new System.ArgumentNullException(nameof(owner));
            Message = message ?? throw new System.ArgumentNullException(nameof(message));
        }

        /// <summary>The id of what has the problem.</summary>
        public string Owner { get; }

        public string Message { get; }

        public override string ToString() => $"{Owner}: {Message}";
    }
}
