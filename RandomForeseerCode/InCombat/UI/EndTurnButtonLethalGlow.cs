using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace RandomForeseer.InCombat.UI;

internal static class EndTurnButtonLethalGlow
{
    private const string GlowName = $"{Entry.ModId}LethalGlow";
    private const string PulseName = $"{Entry.ModId}LethalGlowPulse";
    private static readonly Color GlowColor = new(1f, 0.09f, 0.06f);

    public static void SetVisible(bool visible)
    {
        if (NCombatRoom.Instance is not
            {
                Ui.EndTurnButton: { _glow: TextureRect glow, _glowVfx: TextureRect pulse }
            })
        {
            return;
        }

        var visuals = glow.GetParent();
        var warning = visuals.GetNodeOrNull<TextureRect>(GlowName);
        if (warning is null && !visible)
        {
            return;
        }

        warning ??= CreateLayer(glow, GlowName, GlowColor with { A = 0.75f });
        var warningPulse = visuals.GetNodeOrNull<TextureRect>(PulseName) ?? CreatePulse(pulse);

        // The original tweens keep running so their glow can resume when the warning clears.
        warning.Visible = visible;
        warningPulse.Visible = visible;
        glow.Visible = !visible;
        pulse.Visible = !visible;
    }

    private static TextureRect CreateLayer(TextureRect source, string name, Color color)
    {
        var layer = (TextureRect)source.Duplicate(0);
        layer.Name = name;
        layer.Modulate = color;
        layer.Scale = Vector2.One * 0.5f;
        layer.Hide();
        source.AddSibling(layer);
        return layer;
    }

    private static TextureRect CreatePulse(TextureRect source)
    {
        const double duration = 1.5;
        var pulse = CreateLayer(source, PulseName, GlowColor with { A = 0f });
        var tween = pulse.CreateTween().SetParallel().SetLoops();
        tween.TweenProperty(pulse, "scale", Vector2.One * 0.7f, duration)
            .From(Vector2.One * 0.5f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Quart);
        tween.TweenProperty(pulse, "modulate:a", 0f, duration).From(0.4f);
        tween.Stop();

        pulse.VisibilityChanged += () =>
        {
            if (pulse.IsVisibleInTree())
            {
                tween.Play();
            }
            else
            {
                tween.Stop();
            }
        };
        return pulse;
    }
}
