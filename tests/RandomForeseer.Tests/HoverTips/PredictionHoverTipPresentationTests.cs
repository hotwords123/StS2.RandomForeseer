using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.HoverTips;

/// <summary>
/// Checks that <see cref="PredictionHoverTipPresentation"/> retains shared tips and resolves bundles
/// independently on each page without constructing Godot controls.
/// </summary>
[Collection(GameTestCollection.Name)]
public sealed class PredictionHoverTipPresentationTests : GameTestBase
{
    [Fact]
    public void CyclingPagesKeepsSharedTipsAndExpandsOnlyTheLoneBundle()
    {
        ModelDb.Inject(typeof(StrikeIronclad));
        ModelDb.Inject(typeof(DefendIronclad));
        var strike = ModelDb.Card<StrikeIronclad>();
        var defend = ModelDb.Card<DefendIronclad>();
        var vanilla = new CardHoverTip(strike);
        var shared = PredictionHoverTipFactory.CardBundle([strike, defend]);
        var pages = PredictionHoverTipFactory.Pages([default(HoverTip)], [PredictionHoverTipFactory.Card(defend)]);
        var presentation = new PredictionHoverTipPresentation(
            [vanilla, shared, pages],
            new ModSettings { PredictionCardHoverTipOrder = PredictionHoverTipOrder.BeforeVanilla });

        AssertFirstPage();
        presentation.MoveNext();
        Assert.Collection(
            presentation.Current,
            tip => Assert.IsType<PredictionCardBundleHoverTip>(tip),
            tip => Assert.IsType<DefendIronclad>(Assert.IsType<PredictionCardHoverTip>(tip).Card),
            tip => Assert.IsType<CardHoverTip>(tip));

        presentation.MoveNext();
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
