using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.InCombat.Mirrors.Cards.OnPlay;
using RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.Combat;

/// <summary>Executes <see cref="CardOnPlayInferrer"/> handlers inferred from the installed game's OnPlay IL.</summary>
[Collection(GameTestCollection.Name)]
public sealed class CardOnPlayInferenceTests() : GameTestBase(allowInference: true)
{
    [Fact]
    public void UpgradedPutrefyAppliesDebuffsInOrderThroughArtifact()
    {
        using var combat = new TestCombat();
        combat.ArrangePower<ArtifactPower>(combat.Enemy, 1);
        var source = combat.ArrangeCard<Putrefy>(pile: PileType.Play);
        source.UpgradeInternal();
        source.FinalizeUpgradeInternal();

        RunInferredPlay(combat, source);

        Assert.False(combat.Simulator.State.HasPower<ArtifactPower>(combat.Enemy));
        Assert.False(combat.Simulator.State.HasPower<WeakPower>(combat.Enemy));
        Assert.Equal(3, combat.Simulator.State.GetPowerAmount<VulnerablePower>(combat.Enemy));
    }

    [Fact]
    public void GoForTheEyesInfersAttackWithoutUnconditionalWeak()
    {
        using var combat = new TestCombat();
        var source = combat.ArrangeCard<GoForTheEyes>(pile: PileType.Play);

        RunInferredPlay(combat, source);

        Assert.True(combat.Simulator.State.GetCreature(combat.Enemy).CurrentHp < combat.Enemy.CurrentHp);
        Assert.False(combat.Simulator.State.HasPower<WeakPower>(combat.Enemy));
    }

    private static void RunInferredPlay(TestCombat combat, CardModel source)
    {
        combat.BeginPrediction();
        var card = combat.Predicted(source);
        var handler = CardOnPlayInferrer.Infer(source.GetType(), AccessTools.Method(source.GetType(), "OnPlay"));
        Assert.NotNull(handler);
        handler(card.MutablePreview, new CardOnPlayMirrorContext
        {
            Simulator = combat.Simulator,
            Card = card,
            CardPlay = TestCombat.Play(card, target: combat.Enemy)
        });
    }
}
