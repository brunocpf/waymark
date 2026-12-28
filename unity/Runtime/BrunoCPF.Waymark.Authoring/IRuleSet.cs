using System.Collections.Generic;

namespace BrunoCPF.Waymark.Authoring
{
    /// <summary>An asset that checks its content as a whole, for the Inspector, builds and tests.</summary>
    public interface IRuleSet
    {
        /// <summary>Every problem; empty when it's sound.</summary>
        IReadOnlyList<Problem> Check();
    }
}
