using System;
using System.Collections.Generic;
using System.Linq;

namespace BrunoCPF.Waymark.Authoring
{
    /// <summary>Builds an asset's parts and notes every problem with where it is, instead of stopping at the first.</summary>
    internal sealed class AssetBuild
    {
        private readonly string _owner;

        public AssetBuild(string owner) => _owner = owner;

        public List<Problem> Problems { get; } = new List<Problem>();

        /// <summary>A part; null when it has a problem.</summary>
        public T? Try<T>(string where, Func<T> build)
            where T : class
        {
            try
            {
                return build();
            }
            catch (ArgumentException error)
            {
                // A parameter name means nothing to whoever edits the asset.
                string message = error.ParamName is null
                    ? error.Message
                    : error.Message.Replace($" (Parameter '{error.ParamName}')", "").Replace($"\nParameter name: {error.ParamName}", "");
                Add(where, message);
                return null;
            }
        }

        /// <summary>An optional part; null when it's empty or has a problem.</summary>
        public Condition? Try(string where, ConditionNode? node) => node is null ? null : Try(where, node.Build);

        public object? Try(string where, RewardNode? node) => node is null ? null : Try(where, node.Build);

        /// <summary>A list's parts, without the ones that have a problem.</summary>
        public List<TOut> Each<TIn, TOut>(string where, IReadOnlyList<TIn> list, Func<string, TIn, TOut?> build)
            where TOut : class =>
            list.Select((one, i) => build($"{where} {i + 1}", one)).Where(static built => built != null).ToList()!;

        public void Add(string where, string message) =>
            Problems.Add(new Problem(_owner, where.Length == 0 ? message : $"{where}: {message}"));

        /// <exception cref="ArgumentException">There are problems.</exception>
        public static T Finish<T>(T? built, IReadOnlyList<Problem> problems)
            where T : class =>
            built is null || problems.Count > 0
                ? throw new ArgumentException(string.Join("\n", problems))
                : built;
    }
}
