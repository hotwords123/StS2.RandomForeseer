using System.Reflection;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal enum PowerTarget
{
    Owner,
    Selected,
    HittableEnemies
}

internal readonly record struct PowerAmount(Func<CardModel, decimal> Read)
{
    public PowerAmount(decimal constant) : this(_ => constant)
    {
    }
}

internal sealed record PowerApplicationRecipe(
    Type PowerType,
    PowerTarget Target,
    PowerAmount Amount,
    int CaptureIndex = -1)
{
    private static readonly MethodInfo ApplyMethod = typeof(PowerApplicationRecipe)
        .GetMethod(nameof(Apply), BindingFlags.NonPublic | BindingFlags.Instance)!;

    // Close Apply<T> when inferring the card type. Each invocation uses the current preview and target.
    public Action<CardOnPlayMirrorContext, decimal> BindApply() =>
        ApplyMethod.MakeGenericMethod(PowerType).CreateDelegate<Action<CardOnPlayMirrorContext, decimal>>(this);

    private void Apply<T>(CardOnPlayMirrorContext context, decimal amount) where T : PowerModel
    {
        switch (Target)
        {
            case PowerTarget.Owner:
                context.ApplyPower<T>(context.PreviewCard.Owner.Creature, amount);
                break;

            case PowerTarget.Selected:
                context.ApplyPower<T>(context.Target, amount);
                break;

            case PowerTarget.HittableEnemies:
                context.ApplyPower<T>(context.State.HittableEnemies, amount);
                break;
        }
    }
}
