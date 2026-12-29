using RandomForeseer.Api;
using RandomForeseer.Common;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.Compatibility;

/// <summary>Checks decision and notification routing after a partial <see cref="DecisionProviders{TProvider}.Fork"/>.</summary>
/// <remarks>The throwing provider exercises the game logger through the isolated fixture.</remarks>
[Collection(GameTestCollection.Name)]
public sealed class DecisionProvidersTests : GameTestBase
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedForkBlocksOnlyDecisionsThatReachItOnTheBranch(bool throws)
    {
        var middle = new Provider("middle", () => throws ? throw new InvalidOperationException() : null);
        var parent = DecisionProviders<Provider>.Create(
            [_ => new("first"), provider => provider, _ => new("last")],
            middle)!;

        // Activate every provider before forking, including those after the failed slot.
        Assert.Equal(DecisionKind.Handled, Pick(parent, "last"));
        var branch = parent.Fork();

        Assert.Equal(DecisionKind.Handled, Pick(branch, "first"));
        Assert.Equal(DecisionKind.Unsupported, Pick(branch, "last"));
        Assert.Equal(DecisionKind.Unsupported, Pick(branch.Fork(), "last"));
        Assert.Equal(DecisionKind.Handled, Pick(parent, "last"));

        List<string> notified = [];
        Assert.False(branch.Notify(notified, 0, static (provider, names, _) => names.Add(provider.Name)));
        Assert.Equal(["first", "last"], notified);
    }

    private static DecisionKind Pick(DecisionProviders<Provider> providers, string name) =>
        providers.Invoke(new Request(name), static (provider, request) =>
            provider.Name == request.Name ? Decision.Handled(provider.Name) : Decision<string>.NotHandled).Kind;

    private readonly record struct Request(string Name) : IDecisionContext<string>
    {
        public bool IsValidResult(string result) => result == Name;
    }

    private sealed record Provider(string Name, Func<Provider?>? OnFork = null) : IDecisionProvider<Provider>
    {
        public Provider? Fork() => OnFork == null ? this : OnFork();
    }
}
