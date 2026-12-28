using System;
using R3;
using BrunoCPF.Waymark;
using BrunoCPF.Waymark.Reactive;
using BrunoCPF.Waymark.Unlocks;

namespace Examples.Action
{
    /// <summary>No quests at all: abilities gated by flags, in a few lines, with events or with R3.</summary>
    public sealed class Game
    {
        private static readonly FeatureId DoubleJump = "double-jump";

        public IDisposable Run(Action<string, bool> setButton)
        {
            var facts = new GameFacts();
            var abilities = new FeatureUnlocks(facts, new[]
            {
                new Feature(DoubleJump, new Flag("winged-boots")),
                new Feature("glide", new Flag("feather"), requires: new[] { DoubleJump }),
            });

            abilities.Changed += (feature, state) => setButton(feature.Value, state.IsUsable);
            facts.Begin();
            facts.Set("winged-boots");

            return abilities.Observe("glide").Subscribe(state => setButton("glide", state.IsUsable));
        }
    }
}
