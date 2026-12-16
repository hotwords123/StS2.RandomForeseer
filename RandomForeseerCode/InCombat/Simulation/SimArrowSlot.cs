using MegaCrit.Sts2.Core.Entities.FoolArrows;
using MegaCrit.Sts2.Core.Entities.Players;

namespace RandomForeseer.InCombat.Simulation;

/// <summary>Mirrors <see cref="ArrowSlot"/>.</summary>
internal sealed class SimArrowSlot(Player owner, ArrowSlot? source = null)
{
    public Player Owner { get; } = owner;

    public ArrowSlot? Source { get; } = source;

    public ArrowStatus Status { get; set; } = source?.Status ?? ArrowStatus.Retrieved;

    public bool IsAvailable => Status == ArrowStatus.Retrieved;
}
