using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using RandomForeseer.Data;
using RandomForeseer.Localization;
using STS2RitsuLib.RuntimeInput;

namespace RandomForeseer.HoverTips;

internal static class PredictionPageInput
{
    // Clearing the shortcut in settings leaves wheel and controller navigation available.
    public static string KeyboardBinding =>
        RuntimeHotkeyService.NormalizeOrDefault(ModData.Settings.PredictionHoverTipPageKey, string.Empty);

    public static bool IsControllerPagePress(InputEvent input)
    {
        // Once vanilla translates the input to Page Right, keyboard and controller presses are
        // indistinguishable. Match the configured controller action before that translation.
        var action = MegaInput.viewExhaustPileAndTabRight;
        return input is InputEventJoypadButton or InputEventJoypadMotion or InputEventAction &&
               NControllerManager.Instance?.InputType == InputType.Controller &&
               NInputManager.Instance is { } inputs &&
               inputs._controllerInputMap.TryGetValue(action, out var button) &&
               input.IsActionPressed(button) &&
               NHotkeyManager.Instance?.GetFiringPressedBinding(action) == null &&
               NHotkeyManager.Instance?.GetFiringReleasedBinding(action) == null;
    }

    public static string GetHint()
    {
        var mode = NControllerManager.Instance?.InputType;
        if (mode == InputType.Controller)
        {
            var icon = NInputManager.Instance?.GetHotkeyIcon(MegaInput.viewExhaustPileAndTabRight);
            if (icon?.ResourcePath is { Length: > 0 } path)
            {
                const int height = 24;
                var width = Mathf.RoundToInt(height * icon.GetWidth() / (float)icon.GetHeight());
                return $"[img={width}x{height}]{path}[/img] ";
            }

            // Steam Input can generate a texture at runtime without a path usable by BBCode.
            return ModLocalization.Text("page_input.controller").GetFormattedText();
        }

        var hint = ModLocalization.Text(mode == InputType.KeyboardOnlyMode
            ? "page_input.keyboard"
            : "page_input.mouse_keyboard");
        hint.Add("Key", KeyboardBinding);
        return hint.GetFormattedText();
    }
}
