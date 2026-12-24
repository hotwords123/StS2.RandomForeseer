using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.HoverTips;

/// <summary>
/// Checks that <see cref="PredictionHoverTipPresentation"/> applies removals and resolves bundles
/// independently on each page while preserving shared predictions, without constructing Godot controls.
/// </summary>
[Collection(GameTestCollection.Name)]
public sealed class PredictionHoverTipPresentationTests : GameTestBase
{
    [Fact]
    public void RemovalOnlyHidesMatchingVanillaTipsOnItsPage()
    {
        ModelDb.Inject(typeof(StrikeIronclad));
        var strike = ModelDb.Card<StrikeIronclad>();
        var removeCards = PredictionHoverTipFactory.RemoveVanilla(static tip => tip is CardHoverTip);
        var pages = PredictionHoverTipFactory.Pages([removeCards], []);
        var presentation = new PredictionHoverTipPresentation(
            [new CardHoverTip(strike), default(HoverTip), PredictionHoverTipFactory.Card(strike), pages],
            new ModSettings { PredictionCardHoverTipOrder = PredictionHoverTipOrder.AfterVanilla });

        Assert.Collection(
            presentation.Current,
            tip => Assert.IsType<HoverTip>(tip),
            tip => Assert.IsType<PredictionCardHoverTip>(tip));

        presentation.MoveNext();
        Assert.Contains(presentation.Current, tip => tip.GetType() == typeof(CardHoverTip));
    }

    [Fact]
    public void CyclingPagesKeepsSharedTipsAndExpandsOnlyTheLoneBundle()
    {
        ModelDb.Inject(typeof(StrikeIronclad));
        ModelDb.Inject(typeof(DefendIronclad));
        var strike = ModelDb.Card<StrikeIronclad>();
        var defend = ModelDb.Card<DefendIronclad>();
        var vanilla = new CardHoverTip(strike);
        var shared = PredictionHoverTipFactory.CardBundle([strike, defend]);
        var pages = PredictionHoverTipFactory.Pages(
            [default(HoverTip)],
            [PredictionHoverTipFactory.Card(defend)],
            [PredictionHoverTipFactory.Card(strike)]);
        var presentation = new PredictionHoverTipPresentation(
            [vanilla, shared, pages],
            new ModSettings { PredictionCardHoverTipOrder = PredictionHoverTipOrder.BeforeVanilla });

        AssertFirstPage();

        presentation.MovePrevious();
        Assert.IsType<StrikeIronclad>(Assert.Single(presentation.Current.OfType<PredictionCardHoverTip>()).Card);

        presentation.MoveNext();
        AssertFirstPage();

        presentation.MoveNext();
        Assert.Collection(
            presentation.Current,
            tip => Assert.IsType<PredictionCardBundleHoverTip>(tip),
            tip => Assert.IsType<DefendIronclad>(Assert.IsType<PredictionCardHoverTip>(tip).Card),
            tip => Assert.IsType<CardHoverTip>(tip));

        presentation.MovePrevious();
        AssertFirstPage();

        void AssertFirstPage()
        {
            Assert.Collection(
                presentation.Current,
                tip => Assert.IsType<StrikeIronclad>(Assert.IsType<PredictionCardHoverTip>(tip).Card),
                tip => Assert.IsType<DefendIronclad>(Assert.IsType<PredictionCardHoverTip>(tip).Card),
                tip => Assert.IsType<CardHoverTip>(tip),
                tip => Assert.IsType<HoverTip>(tip));
        }
    }
}
