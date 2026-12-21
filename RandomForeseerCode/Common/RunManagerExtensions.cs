using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace RandomForeseer.Common;

internal static class RunManagerExtensions
{
    public static NetGameType GetCurrentNetGameType(this RunManager manager) =>
        manager is { IsInProgress: true, NetService: { } netService }
            ? netService.Type
            : NetGameType.None;
}
