using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.FoolArrows;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;
using RandomForeseer.Utils;

namespace RandomForeseer.InCombat.Simulation;

internal sealed class SimPlayerCombatState(PlayerCombatState liveState)
{
    private int _cardOrPotionEffectDepth;

    private List<SimArrowSlot> ArrowSlots => field ??=
        [.. liveState.Arrows.Select(arrow => new SimArrowSlot(arrow.owner, arrow))];

    public PlayerTurnPhase Phase { get; set; } = liveState.Phase;

    public bool IsExecutingCardOrPotionEffect => _cardOrPotionEffectDepth > 0;

    public SimOrbQueue OrbQueue => field ??= new SimOrbQueue(liveState.OrbQueue);

    public IReadOnlyList<SimArrowSlot> Arrows => ArrowSlots;

    public void GainArrow() => ArrowSlots.Add(new SimArrowSlot(liveState._player));

    public SimArrowSlot GetArrowSlot(ArrowSlot source) => ArrowSlots.First(arrow => arrow.Source == source);

    public int AvailableArrowCount => ArrowSlots.Count(arrow => arrow.IsAvailable);

    public SimCardPile Hand => field ??= new SimCardPile(liveState.Hand);

    public SimCardPile DrawPile => field ??= new SimCardPile(liveState.DrawPile);

    public SimCardPile DiscardPile => field ??= new SimCardPile(liveState.DiscardPile);

    public SimCardPile ExhaustPile => field ??= new SimCardPile(liveState.ExhaustPile);

    public SimCardPile PlayPile => field ??= new SimCardPile(liveState.PlayPile);

    public IReadOnlyList<SimCardPile> AllPiles => [Hand, DrawPile, DiscardPile, ExhaustPile, PlayPile];

    public IEnumerable<PredictedCard> AllCards => AllPiles.SelectMany(pile => pile.Cards);

    public int Energy { get; private set; } = liveState.Energy;

    public int Stars { get; private set; } = liveState.Stars;

    /// <summary>
    /// Mirrors <see cref="CombatManager.BeginCardOrPotionEffect"/> and <see cref="CombatManager.EndCardOrPotionEffect"/>.
    /// </summary>
    public IDisposable BeginCardOrPotionEffect()
    {
        _cardOrPotionEffectDepth++;
        return new DisposableAction(() => _cardOrPotionEffectDepth--);
    }

    public PredictedCard? FindCard(CardModel card)
    {
        return AllCards.FirstOrDefault(predicted => predicted.References(card));
    }

    public SimCardPile? GetCardPile(PileType type)
    {
        return type switch
        {
            PileType.None => null,
            PileType.Draw => DrawPile,
            PileType.Hand => Hand,
            PileType.Discard => DiscardPile,
            PileType.Exhaust => ExhaustPile,
            PileType.Play => PlayPile,
            PileType.Deck => throw new ArgumentOutOfRangeException(nameof(type), type, "Deck is not a combat pile."),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, $"Unknown pile type: {type}.")
        };
    }

    // Mirrors PlayerCombatState.GainEnergy.
    public void GainEnergy(decimal amount)
    {
        Energy = (int)Math.Clamp(Energy + amount, 0m, Really.bigNumber);
    }

    // Mirrors PlayerCombatState.LoseEnergy.
    public void LoseEnergy(decimal amount)
    {
        Energy = (int)Math.Clamp(Energy - amount, 0m, Really.bigNumber);
    }

    // Mirrors PlayerCombatState.GainStars.
    public void GainStars(decimal amount)
    {
        Stars = (int)Math.Clamp(Stars + amount, 0m, Really.bigNumber);
    }

    // Mirrors PlayerCombatState.LoseStars.
    public void LoseStars(decimal amount)
    {
        Stars = (int)Math.Clamp(Stars - amount, 0m, Really.bigNumber);
    }

    /// <summary>
    /// Mirrors <see cref="PlayerCombatState.EndOfTurnCleanup"/> using only the mutable preview cards.
    /// </summary>
    public void EndOfTurnCleanup()
    {
        foreach (var card in AllCards)
        {
            card.MutablePreview.EndOfTurnCleanup();
        }
    }
}
