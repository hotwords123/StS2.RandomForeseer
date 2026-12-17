using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Orbs;
using MegaCrit.Sts2.addons.mega_text;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Projection;

namespace RandomForeseer.InCombat.Nodes;

internal readonly record struct DamageIndicatorSection(
    TargetDamagePrediction Detail,
    bool HasRisk);

internal sealed partial class NCombatPredictionDamageIndicator : MarginContainer
{
    private const float EnemyIntentGap = 12f;
    private const float DesiredCreatureGap = 30f;
    private const float RetainedCreatureGap = 6f;
    private const float DesiredObstacleGap = 12f;
    private const float RetainedObstacleGap = 4f;
    private const float DescentThreshold = 30f;
    private const ulong DescentDelayMs = 150;

    private static readonly Color DefaultOutlineColor = StsColors.halfTransparentBlack;
    private static readonly Color BlockedOutlineColor = new("2B5A85");
    private static readonly Color LethalOutlineColor = new("900000");

    private readonly NCreature _creatureNode;

    private readonly HBoxContainer _sourceIcons;
    private readonly Control _numberSpacer;
    private readonly HBoxContainer _damageLabels;
    private readonly MegaRichTextLabel _primaryDamageLabel;
    private readonly MegaRichTextLabel _secondaryDamageLabel;

    private IEnumerable<IHoverTip> _hoverTips = [];
    private bool _isHovering;
    private float? _verticalOffset;
    private ulong? _descentPendingSinceMs;

    public NCombatPredictionDamageIndicator(NCreature creatureNode)
    {
        _creatureNode = creatureNode;

        ZIndex = 9;
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeConstantOverride("margin_left", 10);
        AddThemeConstantOverride("margin_top", 4);
        AddThemeConstantOverride("margin_right", 10);
        AddThemeConstantOverride("margin_bottom", 4);

        var content = new HBoxContainer
        {
            Name = "Content",
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        content.AddThemeConstantOverride("separation", 0);
        _sourceIcons = new HBoxContainer
        {
            Name = "SourceIcons",
            MouseFilter = MouseFilterEnum.Ignore
        };
        _sourceIcons.AddThemeConstantOverride("separation", 0);
        content.AddChild(_sourceIcons);
        _numberSpacer = new Control
        {
            Name = "NumberSpacer",
            CustomMinimumSize = new Vector2(10f, 40f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        content.AddChild(_numberSpacer);

        _primaryDamageLabel = CreateDamageLabel("PrimaryDamageLabel");
        _secondaryDamageLabel = CreateDamageLabel("SecondaryDamageLabel");
        _damageLabels = new HBoxContainer
        {
            Name = "DamageLabels",
            CustomMinimumSize = new Vector2(20f, 40f),
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        _damageLabels.AddThemeConstantOverride("separation", 0);
        _damageLabels.AddChild(_primaryDamageLabel);
        _damageLabels.AddChild(_secondaryDamageLabel);
        content.AddChild(_damageLabels);
        AddChild(content);

        Connect(Control.SignalName.MouseEntered, Callable.From(OnMouseEntered));
        Connect(Control.SignalName.MouseExited, Callable.From(OnMouseExited));
        _creatureNode.Connect(Node.SignalName.TreeExiting, Callable.From(this.QueueFreeSafely));
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree() && !IsQueuedForDeletion())
        {
            RefreshPresentation();
        }
    }

    private static MegaRichTextLabel CreateDamageLabel(string name)
    {
        var label = new MegaRichTextLabel
        {
            Name = name,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutoSizeEnabled = false,
            BbcodeEnabled = true,
            FitContent = true,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ScrollActive = false,
            ClipContents = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        label.AddThemeFontOverride(
            ThemeConstants.RichTextLabel.NormalFont,
            PreloadManager.Cache.GetAsset<Font>("res://themes/kreon_bold_glyph_space_one.tres"));
        label.AddThemeColorOverride(ThemeConstants.RichTextLabel.DefaultColor, StsColors.cream);
        label.AddThemeColorOverride(ThemeConstants.RichTextLabel.FontShadowColor, StsColors.quarterTransparentBlack);
        label.AddThemeConstantOverride("shadow_offset_x", 3);
        label.AddThemeConstantOverride("shadow_offset_y", 3);
        label.AddThemeConstantOverride("outline_size", 8);
        label.AddThemeConstantOverride("shadow_outline_size", 0);
        label.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.NormalFontSize, 22);
        return label;
    }

    public void SetPrediction(DamageIndicatorSection? primary, DamageIndicatorSection? secondary)
    {
        ClearSourceIcons();
        var secondaryModulation = Colors.White with { A = ModData.Settings.EndTurnDamageIndicatorOpacity / 100f };
        var primaryShown = ShowSection(_primaryDamageLabel, primary, Colors.White);
        var secondaryShown = ShowSection(
            _secondaryDamageLabel,
            secondary,
            secondaryModulation,
            prefix: primaryShown ? "+" : "");

        var showNumbers = primaryShown || secondaryShown;
        _numberSpacer.Visible = showNumbers;
        _damageLabels.Visible = showNumbers;

        Size = GetCombinedMinimumSize();
        if (IsVisibleInTree())
        {
            RefreshPresentation();
        }
    }

    public void SetHoverTips(IEnumerable<IHoverTip> hoverTips)
    {
        _hoverTips = hoverTips;

        if (_isHovering)
        {
            ShowHoverTips();
        }
    }

    private bool ShowSection(
        MegaRichTextLabel label,
        DamageIndicatorSection? section,
        Color modulation,
        string prefix = "")
    {
        if (section is not { } shown)
        {
            label.Hide();
            return false;
        }

        var sourceGroups = shown.Detail.Entries
            .GroupBy(static entry => entry.Source is MonsterModel ? null : entry.Source.Id);

        foreach (var group in sourceGroups)
        {
            var source = group.First().Source;
            var hitCount = group.Count(static entry => entry.IsDamageLike);
            var sourceIcon = source switch
            {
                MonsterModel when group.All(static entry => entry.IsSkippedByStun) =>
                    NCombatPredictionSourceIcon.CreateStunnedAttack(),
                MonsterModel => NCombatPredictionSourceIcon.CreateEnemyAttack(
                    _creatureNode.Entity,
                    hitCount,
                    totalDamage: (int)group.Sum(static line => line.Damage)),
                _ => NCombatPredictionSourceIcon.Create(source, hitCount)
            };
            sourceIcon.Modulate = modulation;
            _sourceIcons.AddChildSafely(sourceIcon);
        }

        if (!shown.Detail.HasDamageEffects)
        {
            label.Hide();
            return false;
        }

        label.Show();
        label.Text = prefix + GetAmountText(shown.Detail, shown.HasRisk);
        label.SelfModulate = modulation;
        label.AddThemeColorOverride(ThemeConstants.RichTextLabel.FontOutlineColor, GetOutlineColor(shown.Detail));
        return true;
    }

    private void ClearSourceIcons()
    {
        foreach (var child in _sourceIcons.GetChildren().ToList())
        {
            _sourceIcons.RemoveChildSafely(child);
            child.QueueFreeSafely();
        }
    }

    private void ShowHoverTips()
    {
        _creatureNode.ShowHoverTips(_hoverTips);
    }

    private void OnMouseEntered()
    {
        _isHovering = true;
        _descentPendingSinceMs = null;
        ShowHoverTips();
    }

    private void OnMouseExited()
    {
        _isHovering = false;
        _creatureNode.HideHoverTips();
    }

    private static Color GetOutlineColor(TargetDamagePrediction prediction)
    {
        return prediction switch
        {
            { WasTargetKilled: true } => LethalOutlineColor,
            { TotalUnblockedDamage: 0, TotalDamage: > 0 } => BlockedOutlineColor,
            _ => DefaultOutlineColor
        };
    }

    private static string GetAmountText(TargetDamagePrediction prediction, bool hasRisk)
    {
        var totalDamage = (int)prediction.TotalDamage;
        var totalUnblockedDamage = (int)prediction.TotalUnblockedDamage;

        // Match the repeat count in the vanilla FORMAT_DAMAGE_MULTI intent label.
        var amountText = totalUnblockedDamage == totalDamage
            ? totalUnblockedDamage.ToString()
            : $"{totalUnblockedDamage}[font_size=18]({totalDamage})[/font_size]";

        return hasRisk ? $"{amountText}*" : amountText;
    }

    private void RefreshPresentation()
    {
        if (!_isHovering)
        {
            var creatureY = _creatureNode.GlobalPosition.Y;
            var position = GetIndicatorPosition(GetGlobalRect().Size, creatureY);
            _verticalOffset = position.Y - creatureY;
            if (GlobalPosition != position)
            {
                GlobalPosition = position;
            }
        }

        var currentModulation = Modulate;
        var modulation = _creatureNode.Visuals.Modulate with { A = currentModulation.A };
        if (currentModulation != modulation)
        {
            Modulate = modulation;
        }
    }

    private Vector2 GetIndicatorPosition(Vector2 indicatorSize, float creatureY)
    {
        var intentRect = _creatureNode.IntentContainer.GetGlobalRect();
        var x = intentRect.GetCenter().X - indicatorSize.X / 2f;
        if (_creatureNode.Entity.Side == CombatSide.Enemy)
        {
            return new Vector2(x, intentRect.Position.Y - indicatorSize.Y - EnemyIntentGap);
        }

        var creatureTop = GetCreatureTop() - indicatorSize.Y;
        var desired = new Vector2(x, creatureTop - DesiredCreatureGap);
        var previousY = creatureY + _verticalOffset ?? desired.Y;
        var retained = new Vector2(x, Mathf.Min(previousY, creatureTop - RetainedCreatureGap));

        // Restore the larger gaps when the current position no longer fits within the smaller gaps.
        foreach (var obstacle in GetObstacles(intentRect).OrderByDescending(static rect => rect.Position.Y))
        {
            LiftAboveObstacle(ref desired, obstacle.Grow(DesiredObstacleGap));
            LiftAboveObstacle(ref retained, obstacle.Grow(RetainedObstacleGap));
        }

        if (_verticalOffset is null)
        {
            return desired;
        }

        if (!Mathf.IsEqualApprox(retained.Y, previousY))
        {
            _descentPendingSinceMs = null;
            return retained with { Y = Mathf.Min(desired.Y, retained.Y) };
        }

        if (desired.Y - previousY < DescentThreshold)
        {
            _descentPendingSinceMs = null;
            return retained;
        }

        var now = Time.GetTicksMsec();
        _descentPendingSinceMs ??= now;
        if (now - _descentPendingSinceMs.Value < DescentDelayMs)
        {
            return retained;
        }

        _descentPendingSinceMs = null;
        return desired;

        void LiftAboveObstacle(ref Vector2 candidate, Rect2 obstacle)
        {
            if (new Rect2(candidate, indicatorSize).Intersects(obstacle))
            {
                candidate.Y = obstacle.Position.Y - indicatorSize.Y;
            }
        }
    }

    private float GetCreatureTop()
    {
        var bounds = GetGlobalSkeletonBounds(_creatureNode.Visuals) ?? _creatureNode.Hitbox.GetGlobalRect();
        return bounds.Position.Y;
    }

    private static Rect2? GetGlobalSkeletonBounds(NCreatureVisuals visuals)
    {
        // A Spine binding can exist without a valid Godot object. Do not dispose the sprite's shared skeleton.
        if (visuals.IsUsingPhobiaModeBody ||
            visuals.SpineBody is not { } spineBody || !IsInstanceValid(spineBody.BoundObject) ||
            spineBody.GetSkeleton() is not { } skeleton || !IsInstanceValid(skeleton.BoundObject))
        {
            return null;
        }

        var bounds = skeleton.GetBounds();
        return bounds.HasArea() && bounds.IsFinite()
            ? visuals.Body.GlobalTransform * bounds
            : null;
    }

    private IEnumerable<Rect2> GetObstacles(Rect2 intentRect)
    {
        var hasMonsterIntent = _creatureNode.IntentContainer.GetChildren().Any(static child => child is NIntent);
        var hasPlayerIntent = _creatureNode.PlayerIntentHandler?._hitbox.IsVisibleInTree() == true;

        if (hasMonsterIntent || hasPlayerIntent)
        {
            yield return intentRect;
        }

        var orbManager = _creatureNode.OrbManager;
        if (orbManager == null)
        {
            yield break;
        }

        foreach (var orb in orbManager._orbContainer.GetChildren().OfType<NOrb>())
        {
            yield return orb._selectionReticle.GetGlobalRect();
        }
    }
}
