namespace RandomForeseer.Api;

/// <summary>How Random Foreseer should continue after consulting a provider.</summary>
public enum DecisionKind
{
    /// <summary>Leave provider state unchanged. Try the next provider, then the default prediction.</summary>
    NotHandled,

    /// <summary>Use the supplied value and skip the corresponding default random draws.</summary>
    Handled,

    /// <summary>Skip this effect without trying another provider or the default prediction.</summary>
    Unsupported
}

/// <summary>Creates decisions with the result type inferred from the supplied value.</summary>
public static class Decision
{
    /// <inheritdoc cref="DecisionKind.Handled"/>
    public static Decision<T> Handled<T>(T value) => Decision<T>.Handled(value);
}

/// <summary>A provider's decision and optional value. The default is <see cref="NotHandled"/>.</summary>
public readonly struct Decision<T>
{
    /// <summary>Determines whether the caller can read <see cref="Value"/>.</summary>
    public DecisionKind Kind { get; }

    /// <summary>The value supplied by <see cref="Handled"/>.</summary>
    /// <exception cref="InvalidOperationException">The provider did not supply a value.</exception>
    public T Value => Kind == DecisionKind.Handled
        ? field!
        : throw new InvalidOperationException("Only a handled decision has a value.");

    private Decision(DecisionKind kind, T? value)
    {
        Kind = kind;
        Value = value;
    }

    /// <inheritdoc cref="DecisionKind.NotHandled"/>
    public static Decision<T> NotHandled => default;

    /// <inheritdoc cref="DecisionKind.Handled"/>
    public static Decision<T> Handled(T value) => new(DecisionKind.Handled, value);

    /// <inheritdoc cref="DecisionKind.Unsupported"/>
    public static Decision<T> Unsupported => new(DecisionKind.Unsupported, default);
}

internal interface IDecisionProvider<TProvider> where TProvider : class
{
    /// <summary>Returns an independent branch at the current decision point, or null if unsupported.</summary>
    TProvider? Fork();
}

internal interface IDecisionContext<TResult>
{
    /// <summary>Checks a provider's handled result against the inputs to this decision.</summary>
    bool IsValidResult(TResult result);
}
