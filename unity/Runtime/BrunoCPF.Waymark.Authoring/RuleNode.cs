using System;
using BrunoCPF.Waymark.Quests;

namespace BrunoCPF.Waymark.Authoring
{
    /// <summary>
    /// A piece of a rule edited in the Inspector. Keep one in a <c>[SerializeReference]</c> field typed as
    /// <see cref="GoalNode"/>, <see cref="ConditionNode"/>, <see cref="MeasureNode"/> or <see cref="RewardNode"/>, and the
    /// Inspector offers every serializable class derived from it, the game's own included.
    /// </summary>
    /// <remarks>
    /// Assets keep a node's class name. To rename or move one, mark it with
    /// <see cref="UnityEngine.Scripting.APIUpdating.MovedFromAttribute"/>.
    /// </remarks>
    [Serializable]
    public abstract class RuleNode
    {
        private protected RuleNode()
        {
        }

        /// <summary>A child node that has to be chosen, for use in <c>Build</c>.</summary>
        /// <exception cref="ArgumentException">Nothing is chosen.</exception>
        protected static T Require<T>(T? node, string what)
            where T : class =>
            node == null || node.Equals(null) ? throw new ArgumentException($"Choose the {what}.") : node;
    }

    /// <summary>Something to do in a step. Derive from it to add a goal of the game's own.</summary>
    [Serializable]
    public abstract class GoalNode : RuleNode
    {
        /// <exception cref="ArgumentException">It isn't filled in right; the message goes to whoever edits it.</exception>
        public abstract Goal Build();
    }

    /// <summary>A yes/no question. Derive from it to add a question of the game's own.</summary>
    [Serializable]
    public abstract class ConditionNode : RuleNode
    {
        /// <exception cref="ArgumentException">It isn't filled in right; the message goes to whoever edits it.</exception>
        public abstract Condition Build();
    }

    /// <summary>A number to read. Derive from it to add a number of the game's own.</summary>
    [Serializable]
    public abstract class MeasureNode : RuleNode
    {
        /// <exception cref="ArgumentException">It isn't filled in right; the message goes to whoever edits it.</exception>
        public abstract Measure Build();
    }

    /// <summary>A reward. Derive from it for each kind the game gives.</summary>
    [Serializable]
    public abstract class RewardNode : RuleNode
    {
        /// <returns>What <see cref="IRewards.Give"/> receives.</returns>
        /// <exception cref="ArgumentException">It isn't filled in right; the message goes to whoever edits it.</exception>
        public abstract object Build();
    }

    /// <summary>What the Inspector calls a node; without it, the class name in words.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class NodeNameAttribute : Attribute
    {
        /// <param name="name">Its name; a slash puts it in a submenu ("Combat/Defeat a boss").</param>
        public NodeNameAttribute(string name) => Name = name;

        public string Name { get; }
    }
}
