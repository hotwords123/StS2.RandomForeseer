using MegaCrit.Sts2.Core.Multiplayer.Game;

namespace RandomForeseer.Common;

internal enum PredictionFairness
{
    Fair,
    UnfairInSingleplayer,
    UnfairInAllModes
}

internal static class PredictionFairnessExtensions
{
    extension(PredictionFairness fairness)
    {
        public bool IsFair(NetGameType netGameType) => fairness switch
        {
            PredictionFairness.Fair => true,
            PredictionFairness.UnfairInSingleplayer => netGameType != NetGameType.Singleplayer,
            PredictionFairness.UnfairInAllModes => false,
            _ => throw new ArgumentOutOfRangeException(nameof(fairness), fairness, "Unknown fairness value")
        };
    }
}
