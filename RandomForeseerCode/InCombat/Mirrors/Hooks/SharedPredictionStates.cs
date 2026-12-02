using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;

namespace RandomForeseer.InCombat.Mirrors.Hooks;

internal sealed class FlagPredictionState(bool value)
{
    public bool Value { get; set; } = value;
}

internal sealed class CounterPredictionState(int value)
{
    public int Value { get; set; } = value;
}

internal sealed class CardPlayAmountPredictionState
{
    public Dictionary<CardPlay, int> Amounts { get; } = new(ReferenceEqualityComparer.Instance);
}

internal static class PredictionStateStoreExtensions
{
    extension(PredictionStateStore store)
    {
        public void RecordCardPlayAmount(AbstractModel model, CardPlay cardPlay, int amount)
        {
            store.Get<CardPlayAmountPredictionState>(model).Amounts.Add(cardPlay, amount);
        }

        public bool TryTakeCardPlayAmount(AbstractModel model, CardPlay cardPlay, out int amount)
        {
            return store.Get<CardPlayAmountPredictionState>(model).Amounts.Remove(cardPlay, out amount);
        }
    }
}
