using Godot;
using System.Runtime.CompilerServices;

namespace HarmonicVector.App;

/// <summary>
/// Pro Studio Dark 的共用視覺語言：程式動態建立 StyleBoxFlat，不依賴 Godot 預設灰框。
/// 色彩為午夜碳黑底、半透明面板、細邊框，加上青藍與琥珀兩種強調色。
/// </summary>
public static class UiKit
{
    public static readonly Color Background = new(0.0706f, 0.0784f, 0.1020f); // #12141A
    public static readonly Color Ink = new(0.953f, 0.961f, 0.973f);             // #F3F5F8
    public static readonly Color Muted = new(0.580f, 0.639f, 0.722f);           // #94A3B8
    public static readonly Color Gold = new(0.961f, 0.624f, 0.043f);            // #F59E0B
    public static readonly Color Cyan = new(0.220f, 0.741f, 0.973f);            // #38BDF8
    public static readonly Color Surface = new(0.1176f, 0.1333f, 0.1765f, 0.96f); // #1E222D
    public static readonly Color SurfaceHover = new(0.1608f, 0.1843f, 0.2353f, 0.98f);
    public static readonly Color Line = new(0.1804f, 0.2039f, 0.2745f);        // #2E3446
    public static readonly Color InputSurface = new(0.0745f, 0.0863f, 0.1176f, 0.98f);
    public static readonly Color DarkInk = new(0.055f, 0.063f, 0.085f);
    public static readonly Color Error = new(0.996f, 0.647f, 0.686f);

    private static readonly ConditionalWeakTable<Control, Tween> MotionTweens = new();

    public static Label MakeLabel(string text, int fontSize = 16, Color? color = null, bool wrap = false)
    {
        var label = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color ?? Ink);
        if (wrap)
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    public static Button MakeButton(
        string text,
        Action? onPressed,
        bool primary = false,
        int fontSize = 17,
        float minWidth = 0f,
        bool compact = false,
        Color? accent = null)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(minWidth, compact ? 42f : 54f),
        };

        Color accentColor = accent ?? Gold;
        Color normalBackground = primary ? accentColor : Surface;
        Color hoverBackground = primary ? accentColor.Lerp(Colors.White, 0.16f) : SurfaceHover;
        Color pressedBackground = primary ? accentColor.Darkened(0.14f) : InputSurface;
        Color textColor = primary ? DarkInk : Ink;
        int radius = compact ? 8 : 12;
        int padX = compact ? 14 : 22;
        int padY = compact ? 8 : 12;

        button.AddThemeStyleboxOverride("normal", Box(normalBackground, primary ? accentColor.Lightened(0.12f) : Line, radius, padX, padY));
        button.AddThemeStyleboxOverride("hover", Box(hoverBackground, primary ? accentColor.Lightened(0.35f) : accentColor, radius, padX, padY));
        button.AddThemeStyleboxOverride("pressed", Box(pressedBackground, primary ? accentColor.Lightened(0.25f) : Cyan, radius, padX, padY));
        button.AddThemeStyleboxOverride("disabled", Box(new Color(0.10f, 0.12f, 0.16f, 0.7f), new Color(Line, 0.7f), radius, padX, padY));
        button.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, Colors.White, radius, padX, padY, 2));

        button.AddThemeColorOverride("font_color", textColor);
        button.AddThemeColorOverride("font_hover_color", textColor);
        button.AddThemeColorOverride("font_pressed_color", textColor);
        button.AddThemeColorOverride("font_focus_color", textColor);
        button.AddThemeColorOverride("font_disabled_color", new Color(Muted, 0.52f));
        button.AddThemeFontSizeOverride("font_size", fontSize);

        AttachMotion(button);
        if (onPressed != null)
            button.Pressed += onPressed;
        return button;
    }

    public static PanelContainer MakePanel(Color background, Color border, int radius = 12, int padding = 18)
    {
        var panel = new PanelContainer();
        radius = radius < 8 ? 8 : radius > 12 ? 12 : radius;
        panel.AddThemeStyleboxOverride("panel", Box(background, border, radius, padding, padding, 1));
        return panel;
    }

    public static ColorRect MakeFullRect(Color color)
    {
        var rect = new ColorRect { Color = color };
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }

    /// <summary>OptionButton 與其彈出清單都套用同一個深色主題。</summary>
    public static void StyleOptionButton(OptionButton option, int fontSize = 15)
    {
        option.AddThemeFontSizeOverride("font_size", fontSize);
        option.AddThemeColorOverride("font_color", Ink);
        option.AddThemeColorOverride("font_hover_color", Ink);
        option.AddThemeColorOverride("font_pressed_color", Ink);
        option.AddThemeColorOverride("font_focus_color", Ink);
        option.AddThemeColorOverride("font_disabled_color", new Color(Muted, 0.5f));
        option.AddThemeStyleboxOverride("normal", Box(Surface, Line, 8, 12, 8));
        option.AddThemeStyleboxOverride("hover", Box(SurfaceHover, Cyan, 8, 12, 8));
        option.AddThemeStyleboxOverride("pressed", Box(InputSurface, Cyan, 8, 12, 8));
        option.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, Cyan, 8, 12, 8, 2));
        option.AddThemeStyleboxOverride("disabled", Box(new Color(0.10f, 0.12f, 0.16f, 0.7f), new Color(Line, 0.7f), 8, 12, 8));

        PopupMenu popup = option.GetPopup();
        popup.AddThemeStyleboxOverride("panel", Box(new Color(Surface, 0.995f), Line, 12, 10, 10));
        popup.AddThemeStyleboxOverride("hover", Box(new Color(Cyan, 0.14f), new Color(Cyan, 0.52f), 8, 10, 6));
        popup.AddThemeColorOverride("font_color", Ink);
        popup.AddThemeColorOverride("font_hover_color", Ink);
        popup.AddThemeColorOverride("font_disabled_color", Muted);
        popup.AddThemeFontSizeOverride("font_size", fontSize);
        popup.AddThemeConstantOverride("v_separation", 8);
        AttachMotion(option);
    }

    /// <summary>SpinBox 的內部 LineEdit 沿用輸入框樣式，數值可在八度設定中直接編輯。</summary>
    public static void StyleSpinBox(SpinBox spin, int fontSize = 15)
    {
        spin.AddThemeFontSizeOverride("font_size", fontSize);
        LineEdit? edit = spin.GetLineEdit();
        if (edit != null)
            StyleLineEdit(edit, fontSize);
    }

    /// <summary>音遊歌曲卡的 Button 樣式：84px 高、10px 圓角、hover／pressed／focus 都以 accent 點亮邊框。</summary>
    public static void StyleSongCard(Button button, Color accent)
    {
        button.CustomMinimumSize = new Vector2(0f, 84f);
        button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        button.AddThemeStyleboxOverride("normal", Box(Surface, Line, 10, 20, 10));
        button.AddThemeStyleboxOverride("hover", Box(SurfaceHover, accent, 10, 20, 10, 2));
        button.AddThemeStyleboxOverride("pressed", Box(InputSurface, accent, 10, 20, 10, 2));
        button.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, accent, 10, 20, 10, 2));
        button.AddThemeStyleboxOverride("disabled", Box(new Color(0.10f, 0.12f, 0.16f, 0.7f), new Color(Line, 0.7f), 10, 20, 10));
        button.AddThemeColorOverride("font_color", Ink);
        button.AddThemeColorOverride("font_hover_color", Ink);
        button.AddThemeColorOverride("font_pressed_color", Ink);
        button.AddThemeColorOverride("font_focus_color", Ink);
        button.AddThemeColorOverride("font_disabled_color", Muted);
        button.AddThemeFontSizeOverride("font_size", 18);
        AttachMotion(button, 1.006f, 0.992f);
    }

    /// <summary>把 ScrollContainer 的垂直捲軸美化為細長青藍 grabber，軌道保持低調。</summary>
    public static void StyleScrollBar(VScrollBar bar)
    {
        bar.CustomMinimumSize = new Vector2(10f, 0f);
        bar.AddThemeConstantOverride("minimum_grab_length", 32);
        StyleBoxFlat track = Box(new Color(InputSurface, 0.62f), Colors.Transparent, 5, 3, 3, 0);
        bar.AddThemeStyleboxOverride("scroll", track);
        bar.AddThemeStyleboxOverride("scroll_focus", track);
        bar.AddThemeStyleboxOverride("grabber", Box(new Color(Cyan, 0.55f), Colors.Transparent, 5, 3, 3, 0));
        bar.AddThemeStyleboxOverride("grabber_highlight", Box(new Color(Cyan, 0.92f), Colors.Transparent, 5, 3, 3, 0));
        bar.AddThemeStyleboxOverride("grabber_pressed", Box(Gold, Colors.Transparent, 5, 3, 3, 0));
    }

    /// <summary>手動輸入框：深色玻璃底、1px 邊框，focus 時切換為青藍色。</summary>
    public static void StyleLineEdit(LineEdit edit, int fontSize = 15)
    {
        edit.AddThemeFontSizeOverride("font_size", fontSize);
        edit.AddThemeColorOverride("font_color", Ink);
        edit.AddThemeColorOverride("font_selected_color", Ink);
        edit.AddThemeColorOverride("font_placeholder_color", new Color(Muted, 0.62f));
        edit.AddThemeColorOverride("caret_color", Cyan);
        edit.AddThemeColorOverride("selection_color", new Color(Cyan, 0.28f));
        edit.AddThemeStyleboxOverride("normal", Box(InputSurface, Line, 8, 12, 8));
        edit.AddThemeStyleboxOverride("focus", Box(InputSurface, Cyan, 8, 12, 8, 2));
        edit.AddThemeStyleboxOverride("read_only", Box(new Color(0.10f, 0.115f, 0.15f, 0.9f), Line, 8, 12, 8));
    }

    /// <summary>把 Button 的 hover／press 做成細微 Tween 縮放；不影響排版尺寸。</summary>
    public static void AttachMotion(BaseButton button, float hoverScale = 1.018f, float pressScale = 0.975f)
    {
        button.Resized += () => button.PivotOffset = button.Size * 0.5f;
        button.MouseEntered += () => AnimateScale(button, new Vector2(hoverScale, hoverScale), 0.12);
        button.MouseExited += () => AnimateScale(button, Vector2.One, 0.16);
        button.ButtonDown += () => AnimateScale(button, new Vector2(pressScale, pressScale), 0.06);
        button.ButtonUp += () => AnimateScale(button, Vector2.One, 0.12);
    }

    private static void AnimateScale(Control control, Vector2 target, double duration)
    {
        if (!GodotObject.IsInstanceValid(control))
            return;
        if (MotionTweens.TryGetValue(control, out Tween? previous) && GodotObject.IsInstanceValid(previous))
            previous.Kill();

        Tween tween = control.CreateTween();
        tween.SetTrans(Tween.TransitionType.Cubic);
        tween.SetEase(Tween.EaseType.Out);
        tween.TweenProperty(control, "scale", target, (float)duration);
        MotionTweens.Remove(control);
        MotionTweens.Add(control, tween);
    }

    private static StyleBoxFlat Box(
        Color background,
        Color border,
        int radius,
        int padX,
        int padY,
        int borderWidth = 1)
    {
        var style = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY,
            AntiAliasing = true,
        };
        return style;
    }
}
