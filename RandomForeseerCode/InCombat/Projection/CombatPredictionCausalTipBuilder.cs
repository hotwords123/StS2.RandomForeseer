using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;
using RandomForeseer.HoverTips;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Localization;

namespace RandomForeseer.InCombat.Projection;

/// <summary>
/// Collects causal lines for projected combat effects.
/// </summary>
/// <remarks>
/// Consecutive results are grouped by immutable trace frames and effect kind, so separate card replays remain
/// distinct. Only adjacent identical titles are combined within each line to preserve resolution order.
/// </remarks>
/// <param name="rootFrame">The projector's root action frame, or <see langword="null"/> for end-turn effects.</param>
internal sealed class CombatPredictionCausalTipBuilder(PredictionTraceFrame? rootFrame)
{
    private const int MaxLines = 10;

    private readonly List<CausalGroup> _groups = [];

    /// <summary>
    /// Adds one semantic result accepted for presentation or retained as prerequisite causal context.
    /// </summary>
    /// <remarks>
    /// The entry must be the started/semantic entry rather than a deferred resolution entry so grouping follows the
    /// order perceived by the player. Models should be the snapshots used by the corresponding presentation result.
    /// </remarks>
    public void AddEffect(
        CombatPredictionHistoryEntry entry,
        CausalEffectKind effect,
        IEnumerable<AbstractModel> models)
    {
        if (entry.Trace is { } trace)
        {
            AddGroup(GetCausalCause(trace), effect, models);
        }
    }

    /// <summary>
    /// Finalizes the accumulated groups into one localized HoverTip.
    /// </summary>
    /// <returns>
    /// A tip for end-turn results or for card and potion results that need causal attribution.
    /// </returns>
    /// <remarks>This method must be called only after all relevant history entries have been added in timeline order.</remarks>
    public IHoverTip? Build()
    {
        if (_groups.Count == 0)
        {
            return null;
        }

        if (rootFrame is not null &&
            _groups.All(IsRootDirectEffect) &&
            !_groups.Select(static group => group.SourceFrame).Distinct().Skip(1).Any())
        {
            return null;
        }

        var lines = _groups.Take(MaxLines).Select(FormatGroup).ToList();

        if (_groups.Count > MaxLines)
        {
            var more = ModLocalization.Text("causal_prediction.more");
            more.Add("Count", _groups.Count - MaxLines);
            lines.Add(more.GetFormattedText());
        }

        return PredictionHoverTipFactory.Text(GetRootTipKey(), description =>
        {
            description.Add("Lines", lines);
        });
    }

    private static CausalCause GetCausalCause(PredictionTraceFrame trace)
    {
        var sourceFrame = trace.FindOriginatingEffect() ?? trace;
        return new CausalCause(sourceFrame, trace.Source == sourceFrame.Source ? null : trace);
    }

    private void AddGroup(CausalCause cause, CausalEffectKind effect, IEnumerable<AbstractModel> models)
    {
        CausalGroup group;
        if (_groups is [.., var last] && last.IsMergeableWith(cause, effect))
        {
            group = _groups[^1];
        }
        else
        {
            group = new CausalGroup(cause, effect);
            _groups.Add(group);
        }

        group.Models.AddRange(models);
    }

    private bool IsRootDirectEffect(CausalGroup group)
    {
        return group.ListenerFrame is null && group.SourceFrame.FindOriginatingAction() == rootFrame;
    }

    private static string FormatGroup(CausalGroup group)
    {
        var line = ModLocalization.Text($"causal_prediction.{GetEffectKey(group.Effect)}");
        line.Add("Source", group.Source.GetTitle());
        line.Add("Listener", group.Listener?.GetTitle() ?? string.Empty);
        line.Add("Models", FormatModels(group.Models));
        return line.GetFormattedText();
    }

    private static List<string> FormatModels(List<AbstractModel> models)
    {
        List<string> results = [];
        string? previousTitle = null;
        var count = 0;

        foreach (var model in models)
        {
            var title = model.GetTitle();
            if (previousTitle != null && previousTitle != title)
            {
                results.Add(FormatModel(previousTitle, count));
                count = 0;
            }

            previousTitle = title;
            count++;
        }

        if (previousTitle != null)
        {
            results.Add(FormatModel(previousTitle, count));
        }

        return results;
    }

    private static string FormatModel(string title, int count)
    {
        var model = ModLocalization.Text("causal_prediction.model");
        model.Add("Count", count);
        model.Add("Model", title);
        return model.GetFormattedText();
    }

    private string GetRootTipKey()
    {
        return rootFrame?.Invocation.Action switch
        {
            null => "causal_prediction.end_turn",
            PredictionActionKind.CardPlay => "causal_prediction.card",
            PredictionActionKind.PotionUse => "causal_prediction.potion",
            var action => throw new InvalidOperationException($"Unexpected root action kind {action}.")
        };
    }

    private static string GetEffectKey(CausalEffectKind effect)
    {
        return effect switch
        {
            CausalEffectKind.ChannelOrbs => "channel_orbs",
            CausalEffectKind.DrawCards => "draw_cards",
            CausalEffectKind.GenerateCards => "generate_cards",
            CausalEffectKind.GeneratePotion => "generate_potion",
            CausalEffectKind.PlayCard => "play_card",
            CausalEffectKind.SelectCards => "select_cards",
            CausalEffectKind.PutIntoHand => "put_into_hand",
            CausalEffectKind.HandFull => "hand_full",
            _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, null)
        };
    }

    private sealed class CausalGroup(CausalCause cause, CausalEffectKind effect)
    {
        public CausalCause Cause { get; } = cause;

        public CausalEffectKind Effect { get; } = effect;

        public bool IsHandEntry => Effect is CausalEffectKind.PutIntoHand or CausalEffectKind.HandFull;

        public List<AbstractModel> Models { get; } = [];

        public PredictionTraceFrame SourceFrame => Cause.SourceFrame;

        public PredictionTraceFrame? ListenerFrame => Cause.ListenerFrame;

        public AbstractModel Source => Cause.Source;

        public AbstractModel? Listener => Cause.Listener;

        /// <summary>
        /// For automatic hand entries the listeners are themselves the cards listed in the result,
        /// so one trigger can group multiple responding cards.
        /// </summary>
        public bool IsMergeableWith(CausalCause cause, CausalEffectKind effect)
        {
            return SourceFrame == cause.SourceFrame && Effect == effect && (IsHandEntry || Listener == cause.Listener);
        }
    }

    private readonly record struct CausalCause(
        PredictionTraceFrame SourceFrame,
        PredictionTraceFrame? ListenerFrame)
    {
        public AbstractModel Source => SourceFrame.Source;

        public AbstractModel? Listener => ListenerFrame?.Source;
    }
}

/// <summary>
/// Semantic result kinds that can be described by the chained-effect projection.
/// </summary>
internal enum CausalEffectKind
{
    ChannelOrbs,
    DrawCards,
    GenerateCards,
    GeneratePotion,
    PlayCard,
    SelectCards,
    PutIntoHand,
    HandFull
}
