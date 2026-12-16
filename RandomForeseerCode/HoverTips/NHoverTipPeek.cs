using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Debug;

namespace RandomForeseer.HoverTips;

/// <summary>Uses Peek to hide the shared tooltip layer while the current screen leaves Peek free.</summary>
internal sealed partial class NHoverTipPeek(NGame game, CanvasItem tips) : Node
{
    private bool _hiddenByPeek;

    public static void Attach(NGame game)
    {
        if (game.HoverTipsContainer is CanvasItem tips)
        {
            game.AddChildSafely(new NHoverTipPeek(game, tips));
        }
    }

    public override void _Process(double delta)
    {
        // Leave Peek to selection screens and other buttons that already use it.
        var shouldHide = Input.IsActionPressed(MegaInput.peek) &&
                         !NDevConsole.IsConsoleVisible &&
                         game.HotkeyManager.GetFiringPressedBinding(MegaInput.peek) == null &&
                         game.HotkeyManager.GetFiringReleasedBinding(MegaInput.peek) == null;

        if (shouldHide && tips.Visible)
        {
            tips.Hide();
            _hiddenByPeek = true;
        }
        else if (!shouldHide && _hiddenByPeek)
        {
            tips.Show();
            _hiddenByPeek = false;
        }
    }
}
