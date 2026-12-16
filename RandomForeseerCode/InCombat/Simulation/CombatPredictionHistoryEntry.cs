using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;

namespace RandomForeseer.InCombat.Simulation;

/// <summary>Classifies how a generated card result is determined for projection policy.</summary>
internal enum CardGenerationResultKind
{
    /// <summary>The generated card identity or visible state depends on prediction RNG.</summary>
    Random,

    /// <summary>The result is deterministic but depends on runtime context that is useful to surface.</summary>
    Contextual,

    /// <summary>The source always produces an already-described card result that does not need a prediction tip.</summary>
    Fixed
}

/// <summary>
/// Represents one identity-based occurrence in a combat prediction timeline.
/// </summary>
internal abstract class CombatPredictionHistoryEntry
{
    // The property setters are provided for the sake of object initializers; they should not be modified
    // after construction.
    public int Index { get; set; }
    public PredictionTraceFrame? Trace { get; set; }
    public CombatSide CurrentSide { get; set; }
    public CombatPredictionPhase CurrentPhase { get; set; }
}

internal sealed class CombatPredictionRiskEntry : CombatPredictionHistoryEntry
{
    public required PredictionRiskReason Reason { get; init; }
}

/// <summary>
/// Mirrors <see cref="CardPlayStartedEntry"/>.
/// </summary>
internal sealed class CombatPredictionCardPlayStartedEntry : CombatPredictionHistoryEntry
{
    public required PredictedCard Card { get; init; }
    public required CardPlay CardPlay { get; init; }
}

/// <summary>
/// Mirrors <see cref="CardPlayFinishedEntry"/>.
/// </summary>
internal sealed class CombatPredictionCardPlayFinishedEntry : CombatPredictionHistoryEntry
{
    public required PredictedCard Card { get; init; }
    public required CardPlay CardPlay { get; init; }
    public required bool WasEthereal { get; init; }
}

/// <summary>Mirrors <see cref="MelodiesLostEntry"/>.</summary>
internal sealed class CombatPredictionMelodiesLostEntry : CombatPredictionHistoryEntry
{
    public required Player Player { get; init; }
}

/// <summary>Mirrors <see cref="CardExhaustedEntry"/>.</summary>
internal sealed class CombatPredictionCardExhaustedEntry : CombatPredictionHistoryEntry
{
    public required Creature Actor { get; init; }
}

/// <summary>Mirrors <see cref="PowerReceivedEntry"/>.</summary>
internal sealed class CombatPredictionPowerReceivedEntry : CombatPredictionHistoryEntry
{
    public required PowerModel Power { get; init; }
    public required decimal Amount { get; init; }
    public required int ResultingAmount { get; init; }
    public required Creature? Applier { get; init; }
}

internal sealed class CombatPredictionDamageReceivedEntry : CombatPredictionHistoryEntry
{
    public required Creature Receiver { get; init; }
    public required DamageResult Result { get; init; }
    public required Creature? Dealer { get; init; }
    public required PredictedCard? CardSource { get; init; }
}

internal sealed class CombatPredictionAttackSkippedByStunEntry : CombatPredictionHistoryEntry
{
    public required Creature Receiver { get; init; }
}

// SetMaxHpInternal clamps current HP even if a damage modifier prevented the preceding HP loss.
internal sealed class CombatPredictionHpClampedEntry : CombatPredictionHistoryEntry
{
    public required Creature Receiver { get; init; }
    public required int HpLost { get; init; }
}

internal sealed class CombatPredictionCreatureKilledEntry : CombatPredictionHistoryEntry
{
    public required Creature Receiver { get; init; }

    /// <summary>HP removed by the kill command itself.</summary>
    public required int HpLost { get; init; }

    /// <summary>Whether the kill was prevented by a death-prevention effect.</summary>
    public required bool WasDeathPrevented { get; init; }

    /// <summary>Whether the kill was part of a death-cleanup sequence.</summary>
    public required bool IsDeathCleanup { get; init; }
}

internal sealed class CombatPredictionCreatureHealedEntry : CombatPredictionHistoryEntry
{
    public required Creature Receiver { get; init; }

    /// <summary>Actual HP gained after the heal is capped by max HP.</summary>
    public required int HpHealed { get; init; }

    public required bool WasRevived { get; init; }
}

internal sealed class CombatPredictionCreatureAttackedEntry : CombatPredictionHistoryEntry
{
    public required Creature Attacker { get; init; }
    public required IReadOnlyList<DamageResult> HitResults { get; init; }
}

internal sealed class CombatPredictionEnergySpentEntry : CombatPredictionHistoryEntry
{
    public required Player Player { get; init; }
    public required int Amount { get; init; }
}

internal sealed class CombatPredictionStarsModifiedEntry : CombatPredictionHistoryEntry
{
    public required Player Player { get; init; }
    public required int Amount { get; init; }
}

/// <summary>Mirrors <see cref="ArrowShotEntry"/>.</summary>
internal sealed class CombatPredictionArrowShotEntry : CombatPredictionHistoryEntry
{
    public required SimArrowSlot Slot { get; init; }
}

/// <summary>Records an orb-channel gameplay event.</summary>
internal sealed class CombatPredictionOrbChanneledEntry : CombatPredictionHistoryEntry
{
    public required OrbModel Orb { get; init; }
}

/// <summary>Mirrors <see cref="CardDrawnEntry"/>.</summary>
internal sealed class CombatPredictionCardDrawnEntry : CombatPredictionHistoryEntry
{
    public required Creature Actor { get; init; }
    public required PredictedCard Card { get; init; }
    public required bool FromHandDraw { get; init; }
}

/// <summary>Stores the presentation state after a recorded draw finishes resolving.</summary>
internal sealed class CombatPredictionCardDrawResolvedEntry : CombatPredictionHistoryEntry
{
    public required CombatPredictionCardDrawnEntry OriginalEntry { get; init; }
    public required CardModel PreviewCard { get; init; }
}

/// <summary>Records an explicit card move, including redirection when the requested pile is full.</summary>
internal sealed class CombatPredictionCardMovedEntry : CombatPredictionHistoryEntry
{
    public required CardModel PreviewCard { get; init; }
    public required PileType OldPileType { get; init; }
    public required PileType TargetPileType { get; init; }
    public required PileType ActualPileType { get; init; }
}

/// <summary>Stores the final hand presentation after card costs are randomized.</summary>
internal sealed class CombatPredictionCardCostsRandomizedEntry : CombatPredictionHistoryEntry
{
    public required IReadOnlyList<CardModel> PreviewCards { get; init; }
}

/// <summary>Records selected source-card identities alongside their presentation snapshots.</summary>
internal sealed class CombatPredictionCardsSelectedEntry : CombatPredictionHistoryEntry
{
    public required IReadOnlyList<CardModel> SourceCards { get; init; }
    public required IReadOnlyList<CardModel> PreviewCards { get; init; }
}

/// <summary>Mirrors <see cref="CardGeneratedEntry"/>.</summary>
internal sealed class CombatPredictionCardGeneratedEntry : CombatPredictionHistoryEntry
{
    public required PredictedCard Card { get; init; }
    public required Player? Creator { get; init; }
    public required CardGenerationResultKind ResultKind { get; init; }
}

/// <summary>
/// Stores the generated-card presentation snapshot after resolution; <see cref="PreviewCard"/> is <see langword="null"/>
/// when the card was not added to a pile.
/// </summary>
internal sealed class CombatPredictionCardGenerationResolvedEntry : CombatPredictionHistoryEntry
{
    public required CombatPredictionCardGeneratedEntry OriginalEntry { get; init; }
    public required CardModel? PreviewCard { get; init; }
}

/// <summary>Stores generated card options for presentation.</summary>
internal sealed class CombatPredictionCardGenerationOptionsEntry : CombatPredictionHistoryEntry
{
    public required IReadOnlyList<CardModel> PreviewCards { get; init; }
}

internal sealed class CombatPredictionCardAfflictedEntry : CombatPredictionHistoryEntry
{
    public required PredictedCard Card { get; init; }
    public required AfflictionModel Affliction { get; init; }
}

/// <summary>Stores the card face just before each draw-pile auto-play attempt.</summary>
internal sealed class CombatPredictionAutoPlayFromDrawPileEntry : CombatPredictionHistoryEntry
{
    public required CardModel PreviewCard { get; init; }
}

/// <summary>Stores a generated potion for presentation.</summary>
internal sealed class CombatPredictionPotionGeneratedEntry : CombatPredictionHistoryEntry
{
    public required PotionModel PreviewPotion { get; init; }
}

internal sealed class CombatPredictionBlockGainedEntry : CombatPredictionHistoryEntry
{
    public required Creature Creature { get; init; }
    public required int Amount { get; init; }
    public required CardPlay? CardPlay { get; init; }
    public required ValueProp Props { get; init; }
}
