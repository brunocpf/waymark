using System;
using UnityEngine;

namespace BrunoCPF.Waymark.Authoring
{
    /// <summary>An asset of the game's as the reward itself.</summary>
    [Serializable]
    [NodeName("Asset")]
    public sealed class AssetReward : RewardNode
    {
        [SerializeField] private ScriptableObject? _asset;

        public override object Build() => Require(_asset, "asset");
    }
}
