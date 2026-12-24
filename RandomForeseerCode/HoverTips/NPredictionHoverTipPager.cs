using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using STS2RitsuLib.RuntimeInput;

namespace RandomForeseer.HoverTips;

/// <summary>
/// Keeps the registered set and its owner intact while switching between lazily created page controls.
/// All pages leave the tree together when vanilla removes or replaces the set.
/// </summary>
internal sealed partial class NPredictionHoverTipPager(
    NHoverTipSet tipSet,
    PredictionHoverTipPresentation presentation) : Node
{
    // Reparenting a live set triggers _ExitTree, so let the weak key govern the pager's lifetime.
    private static readonly ConditionalWeakTable<NHoverTipSet, NPredictionHoverTipPager> Pagers = [];

    private readonly Dictionary<int, (VFlowContainer Text, NHoverTipCardContainer Cards)> _containers = new()
    {
        [0] = (tipSet._textHoverTipContainer, tipSet._cardHoverTipContainer)
    };

    private IRuntimeHotkeyHandle? _keyboard;
    private Action? _align;

    public static void Attach(NHoverTipSet tipSet, PredictionHoverTipPresentation presentation)
    {
        var pager = new NPredictionHoverTipPager(tipSet, presentation);
        Pagers.Add(tipSet, pager);
        tipSet.AddChildSafely(pager);
    }

    public static NPredictionHoverTipPager? Find(NHoverTipSet tipSet)
    {
        return Pagers.TryGetValue(tipSet, out var pager) ? pager : null;
    }

    public void RememberAlignment<T>(T target, Action<NHoverTipSet, T> align) where T : Control
    {
        _align = () =>
        {
            if (IsInstanceValid(target) && !target.IsQueuedForDeletion())
            {
                align(tipSet, target);
            }
        };
    }

    public void RememberAlignmentBelow(Vector2 position)
    {
        _align = () => tipSet.SetAlignmentBelow(position);
    }

    public void RememberAlignment(Rect2 rect, HoverTipAlignment alignment)
    {
        // A shop's anchor can include its final tween scale. Keep that geometry as the set follows its owner.
        var offset = rect.Position - tipSet.GlobalPosition;
        _align = () => tipSet.SetAlignment(new Rect2(tipSet.GlobalPosition + offset, rect.Size), alignment);
    }

    public override void _EnterTree()
    {
        if (PredictionPageInput.KeyboardBinding is { Length: > 0 } binding)
        {
            _keyboard = RuntimeHotkeyService.Register(binding, () => ChangePage());
        }
    }

    public override void _ExitTree()
    {
        // The global hotkey router holds a strong reference to the callback while registered.
        _keyboard?.Dispose();
        _keyboard = null;
    }

    public override void _Input(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
        {
            ChangePage(previous: wheel.ButtonIndex == MouseButton.WheelUp);
        }
        else if (PredictionPageInput.IsControllerPagePress(input))
        {
            ChangePage();
        }
    }

    private void ChangePage(bool previous = false)
    {
        if (NDevConsole.IsConsoleVisible || !tipSet.IsVisibleInTree() || tipSet.IsQueuedForDeletion())
        {
            return;
        }

        var owner = tipSet._owner;
        if (!IsInstanceValid(owner) || !owner.IsVisibleInTree() || owner.IsQueuedForDeletion() ||
            !ReferenceEquals(NHoverTipSet._activeHoverTips.GetValueOrDefault(owner), tipSet))
        {
            return;
        }

        // Other mods (including lemonSpire) can look up the displayed containers by their vanilla node paths.
        tipSet._textHoverTipContainer.Name = $"InactiveText{presentation.Index}";
        tipSet._cardHoverTipContainer.Name = $"InactiveCards{presentation.Index}";
        tipSet._textHoverTipContainer.Hide();
        tipSet._cardHoverTipContainer.Hide();

        if (previous)
        {
            presentation.MovePrevious();
        }
        else
        {
            presentation.MoveNext();
        }

        var create = !_containers.TryGetValue(presentation.Index, out var containers);
        if (create)
        {
            // Match NHoverTipSet._Ready. Each page needs its own flow size and card layout context.
            containers = (
                new VFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore },
                new NHoverTipCardContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
            _containers.Add(presentation.Index, containers);
        }

        (tipSet._textHoverTipContainer, tipSet._cardHoverTipContainer) = containers;
        tipSet._textHoverTipContainer.Name = NHoverTipSet._textHoverTipContainerStr;
        tipSet._cardHoverTipContainer.Name = NHoverTipSet._cardHoverTipContainerStr;
        if (create)
        {
            tipSet.AddChildSafely(tipSet._textHoverTipContainer);
            tipSet.AddChildSafely(tipSet._cardHoverTipContainer);
            tipSet.Init(tipSet._owner, presentation.Current);
        }
        else
        {
            tipSet._textHoverTipContainer.Show();
            tipSet._cardHoverTipContainer.Show();
        }

        _align?.Invoke();
        GetViewport().SetInputAsHandled();
    }
}
