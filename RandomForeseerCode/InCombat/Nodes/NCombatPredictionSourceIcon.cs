using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Intents;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.addons.mega_text;
using RandomForeseer.Common;

namespace RandomForeseer.InCombat.Nodes;

// Mirrors the source icon/count layout from res://scenes/combat/power.tscn.
internal sealed partial class NCombatPredictionSourceIcon : Control
{
    public static NCombatPredictionSourceIcon Create(AbstractModel source, int hitCount)
    {
        var icon = PredictionSourceIcon.Create(source, 40f);
        return new NCombatPredictionSourceIcon(icon, hitCount);
    }

    public static NCombatPredictionSourceIcon CreateEnemyAttack(Creature target, int hitCount, int totalDamage)
    {
        var intent = new CombinedAttackIntent(totalDamage);
        var texture = intent.GetTexture([], target);
        if (texture is AtlasTexture atlas && atlas.Margin != default)
        {
            // Use the trimmed atlas region without changing the cached intent texture.
            texture = new AtlasTexture
            {
                Atlas = atlas.Atlas,
                Region = atlas.Region,
                FilterClip = atlas.FilterClip
            };
        }

        var icon = new TextureRect
        {
            Name = "EnemyAttackIcon",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = texture,
            Size = new Vector2(40f, 40f),
            MouseFilter = MouseFilterEnum.Ignore
        };

        return new NCombatPredictionSourceIcon(icon, hitCount);
    }

    public static NCombatPredictionSourceIcon CreateStunnedAttack()
    {
        const string animation = IntentAnimData.stun;
        var frames = new SpriteFrames();
        frames.AddAnimation(animation);
        frames.SetAnimationSpeed(animation, 15f);
        var frameCount = IntentAnimData.GetAnimationFrameCount(animation);
        for (var frame = 0; frame < frameCount; frame++)
        {
            frames.AddFrame(
                animation,
                PreloadManager.Cache.GetTexture2D(IntentAnimData.GetAnimationFrame(animation, frame)));
        }

        var frameSize = frames.GetFrameTexture(animation, 0).GetSize();
        var icon = new AnimatedSprite2D
        {
            Name = "StunnedAttackIcon",
            SpriteFrames = frames,
            Animation = animation,
            Autoplay = animation,
            Position = new Vector2(20f, 20f),
            Scale = Vector2.One * (40f / Math.Max(frameSize.X, frameSize.Y))
        };

        return new NCombatPredictionSourceIcon(icon);
    }

    private NCombatPredictionSourceIcon(CanvasItem icon, int hitCount = 0)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(48f, 40f);
        Size = CustomMinimumSize;

        AddChild(icon);

        if (hitCount == 0)
        {
            return;
        }

        var amountLabel = new MegaLabel
        {
            Name = "AmountLabel",
            Position = new Vector2(-56f, 21f),
            Size = new Vector2(100f, 23f),
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            AutoSizeEnabled = false,
            MaxFontSize = 18
        };
        amountLabel.AddThemeFontOverride(
            ThemeConstants.Label.Font,
            PreloadManager.Cache.GetAsset<Font>("res://themes/kreon_bold_glyph_space_one.tres"));
        amountLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, StsColors.cream);
        amountLabel.AddThemeColorOverride(ThemeConstants.Label.FontShadowColor, new Color("00000030"));
        amountLabel.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, new Color("1F1A15"));
        amountLabel.AddThemeConstantOverride("shadow_offset_x", 3);
        amountLabel.AddThemeConstantOverride("shadow_offset_y", 3);
        amountLabel.AddThemeConstantOverride("outline_size", 10);
        amountLabel.AddThemeConstantOverride("shadow_outline_size", 0);
        amountLabel.AddThemeFontSizeOverride(ThemeConstants.Label.FontSize, 18);
        AddChild(amountLabel);
        amountLabel.SetTextAutoSize($"x{hitCount}");
    }

    private sealed class CombinedAttackIntent(int damage) : AttackIntent
    {
        // GetTexture uses this projected total to select the vanilla damage tier.
        public override int GetTotalDamage(IEnumerable<Creature> targets, Creature owner) => damage;
    }
}
