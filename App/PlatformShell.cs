using Godot;
using HarmonicVector.Core;
using HarmonicVector.EraPast;
using HarmonicVector.Tools;

namespace HarmonicVector.App;

/// <summary>
/// HarmonicVector 的平台入口（主頁 → 三部曲主選單 → 選歌 → 過去演奏）。
/// 三維樂理運算空間是並列於平台下的獨立附加工具，不屬於任何時代模組。
/// </summary>
public partial class PlatformShell : Control
{
    private Node? _screen;
    private readonly List<Button> _songCards = [];
    private readonly Dictionary<Button, Tween> _songCardOffsetTweens = [];
    private ScrollContainer? _songScroll;
    private int _songSelection = -1;
    private bool _songSelectOpen;
    private SongCoverArt? _previewCover;
    private Label? _previewTrack;
    private Label? _previewTitle;
    private Label? _previewCreator;
    private Label? _previewBpm;
    private Label? _previewMeter;
    private Label? _previewKey;
    private Label? _previewInstruments;
    private Label? _previewTagline;
    private Button? _previewPlay;
    private Tween? _previewTween;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ShowHome();
    }

    private void ShowHome()
    {
        Control page = NewPage();
        MarginContainer margin = AddMargins(page, 76, 50, 76, 44);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 14);
        margin.AddChild(column);

        var top = new HBoxContainer();
        top.AddChild(UiKit.MakeLabel("HARMONICVECTOR  /  MUSIC AS GEOMETRY", 14, UiKit.Gold));
        top.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        top.AddChild(UiKit.MakeLabel("PRO STUDIO  /  BUILD 0.3", 12, UiKit.Muted));
        column.AddChild(top);

        column.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        column.AddChild(UiKit.MakeLabel("A MUSIC PLATFORM  /  過去 · 現在 · 未來", 14, UiKit.Cyan));
        column.AddChild(UiKit.MakeLabel("讓音樂，\n長出自己的形狀。", 52));

        Label subtitle = UiKit.MakeLabel(
            "HarmonicVector 用樂理串起三個時代。\n先從過去開始：把每一次彈奏，疊成一小節又一節的樂譜。",
            19,
            UiKit.Muted,
            wrap: true);
        subtitle.CustomMinimumSize = new Vector2(720, 0);
        column.AddChild(subtitle);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });

        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 14);
        actions.AddChild(UiKit.MakeButton("開始遊戲  →", ShowGameSelect, primary: true, fontSize: 19, minWidth: 230));
        actions.AddChild(UiKit.MakeButton("3D 樂理工具  →", ShowHarmonicPlot, fontSize: 17, minWidth: 210, accent: UiKit.Cyan));
        actions.AddChild(UiKit.MakeButton("離開遊戲", QuitGame, fontSize: 17, minWidth: 150));
        column.AddChild(actions);

        column.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        column.AddChild(UiKit.MakeLabel("電鋼琴 MIDI  ·  電腦鍵盤模擬  ·  可選節拍聲  ·  調號自動匹配", 14, UiKit.Muted));
        PresentPage(page);
    }

    private void ShowGameSelect()
    {
        Control page = NewPage();
        MarginContainer margin = AddMargins(page, 68, 38, 68, 30);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        margin.AddChild(column);

        column.AddChild(UiKit.MakeLabel("HARMONICVECTOR  /  MAIN MENU", 13, UiKit.Gold));
        column.AddChild(UiKit.MakeLabel("三部曲主線", 36));
        column.AddChild(UiKit.MakeLabel("過去、現在、未來是三個時代的玩法入口。三維樂理運算空間是平台附加的獨立工具，不屬於未來系列。", 16, UiKit.Muted, wrap: true));
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });

        var row = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 20);
        column.AddChild(row);
        AddModeCard(
            row, "01", "過去", "PAST",
            "電鋼琴與電爵士鼓，把每個小節疊成一首曲子。",
            "進入過去  →", true, ShowSongSelect);
        AddModeCard(
            row, "02", "現在", "PRESENT",
            "下一個玩法的留白。介面 Hook 已預留，玩法尚未接入。",
            "即將開放", false, null);
        AddModeCard(
            row, "03", "未來", "FUTURE",
            "三維音樂節奏軌道與未來玩法。會是獨立的玩法模組，而不是樂理工具。",
            "即將開放", false, null);

        AddToolCard(column);

        var bottom = new HBoxContainer();
        bottom.AddChild(UiKit.MakeButton("← 回到主頁", ShowHome, fontSize: 15, compact: true));
        column.AddChild(bottom);
        PresentPage(page);
    }

    private static void AddModeCard(
        HBoxContainer row,
        string number,
        string title,
        string english,
        string description,
        string actionLabel,
        bool available,
        Action? onPressed)
    {
        PanelContainer card = UiKit.MakePanel(
            UiKit.Surface,
            available ? new Color(UiKit.Gold, 0.45f) : UiKit.Line,
            radius: 22,
            padding: 26);
        card.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        card.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        row.AddChild(card);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 12);
        card.AddChild(content);
        content.AddChild(UiKit.MakeLabel($"{number} / {english}", 13, available ? UiKit.Gold : UiKit.Muted));
        content.AddChild(UiKit.MakeLabel(title, 40, available ? UiKit.Ink : UiKit.Muted));
        content.AddChild(UiKit.MakeLabel(description, 16, UiKit.Muted, wrap: true));
        content.AddChild(UiKit.MakeLabel(available ? "● 可進入" : "○ 尚未接入", 13, available ? UiKit.Cyan : UiKit.Muted));
        content.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });

        Button button = UiKit.MakeButton(actionLabel, onPressed, primary: available);
        button.Disabled = !available;
        content.AddChild(button);
    }

    private void AddToolCard(VBoxContainer column)
    {
        PanelContainer card = UiKit.MakePanel(
            new Color(UiKit.SurfaceHover, 0.88f),
            new Color(UiKit.Cyan, 0.46f),
            radius: 12,
            padding: 16);
        card.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        column.AddChild(card);

        var content = new HBoxContainer();
        content.AddThemeConstantOverride("separation", 18);
        card.AddChild(content);

        var text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 3);
        content.AddChild(text);
        text.AddChild(UiKit.MakeLabel("ADD-ON  /  CORE VISUAL LAB", 13, UiKit.Cyan));
        text.AddChild(UiKit.MakeLabel("三維樂理運算空間  ·  3D Plot Graph", 25, UiKit.Ink));
        text.AddChild(UiKit.MakeLabel(
            "獨立附加工具：把音名或 Hz 輸入轉成 X／Y／Z 三軸，連接點與線段，觀察五度圈與音域濾波。",
            14,
            UiKit.Muted,
            wrap: true));

        Button launch = UiKit.MakeButton(
            "開啟 3D Plot  →", ShowHarmonicPlot, primary: true, fontSize: 17, minWidth: 225, accent: UiKit.Cyan);
        launch.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        content.AddChild(launch);
    }

    private void ShowSongSelect()
    {
        ClearScreen();
        _songSelectOpen = true;
        _songSelection = -1;

        Control page = NewPage();
        MarginContainer margin = AddMargins(page, 56, 26, 48, 24);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        margin.AddChild(column);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 14);
        column.AddChild(header);
        Button back = UiKit.MakeButton("← 返回三部曲", ShowGameSelect, fontSize: 14, compact: true, accent: UiKit.Cyan);
        back.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        header.AddChild(back);

        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", 0);
        header.AddChild(titles);
        titles.AddChild(UiKit.MakeLabel("ERA_PAST  /  SONG SELECT", 13, UiKit.Cyan));
        titles.AddChild(UiKit.MakeLabel("位於過去的現在與未來", 34, UiKit.Ink));
        titles.AddChild(UiKit.MakeLabel("過去 · 靜態五線譜  /  選擇演奏預設", 14, UiKit.Muted));

        Button improv = UiKit.MakeButton(
            "自由即興模式  →", StartFreeImprov, primary: true, fontSize: 16, minWidth: 230, accent: UiKit.Cyan);
        improv.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        header.AddChild(improv);

        var lobby = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        lobby.AddThemeConstantOverride("separation", 18);
        column.AddChild(lobby);

        var listColumn = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1f,
        };
        listColumn.AddThemeConstantOverride("separation", 8);
        lobby.AddChild(listColumn);

        var status = new HBoxContainer();
        status.AddChild(UiKit.MakeLabel($"PLAYLIST  /  {SongCatalog.All.Count:00} TRACKS", 13, UiKit.Gold));
        status.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        status.AddChild(UiKit.MakeLabel("↑↓／滾輪 選擇  ·  ENTER 演奏", 12, UiKit.Muted));
        listColumn.AddChild(status);

        _songScroll = new ScrollContainer
        {
            Name = "SongScroll",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            FollowFocus = true,
        };
        listColumn.AddChild(_songScroll);
        UiKit.StyleScrollBar(_songScroll.GetVScrollBar());

        var listMargin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        listMargin.AddThemeConstantOverride("margin_left", 0);
        listMargin.AddThemeConstantOverride("margin_right", 18);
        listMargin.AddThemeConstantOverride("margin_top", 4);
        listMargin.AddThemeConstantOverride("margin_bottom", 4);
        _songScroll.AddChild(listMargin);
        var list = new VBoxContainer { Name = "SongList", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 10);
        listMargin.AddChild(list);
        list.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        for (int i = 0; i < SongCatalog.All.Count; i++)
            AddSongCard(list, SongCatalog.All[i], i);
        list.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });

        lobby.AddChild(BuildSongPreview());

        var footer = new HBoxContainer();
        footer.AddChild(UiKit.MakeLabel("※ 目前是演奏預設，尚未附加歌曲音頻。", 13, UiKit.Muted));
        footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        footer.AddChild(UiKit.MakeLabel("ENTER／雙擊左側卡片，或按右側 PLAY 開始演奏", 13, UiKit.Muted));
        column.AddChild(footer);
        PresentPage(page);
        Callable.From(() =>
        {
            if (_songSelectOpen && _songCards.Count > 0)
                SelectSong(0, focus: true, animate: false);
        }).CallDeferred();
    }

    private PanelContainer BuildSongPreview()
    {
        PanelContainer panel = UiKit.MakePanel(
            new Color(UiKit.Surface, 0.94f), UiKit.Line, radius: 12, padding: 18);
        panel.Name = "SongPreview";
        panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        panel.SizeFlagsVertical = SizeFlags.ExpandFill;
        panel.SizeFlagsStretchRatio = 1f;

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 10);
        panel.AddChild(content);

        _previewCover = new SongCoverArt
        {
            Name = "CoverArt",
            CustomMinimumSize = new Vector2(0, 185),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        content.AddChild(_previewCover);

        var eyebrow = new HBoxContainer();
        _previewTrack = UiKit.MakeLabel("TRACK 01  /  NOW PREVIEWED", 12, UiKit.Cyan);
        eyebrow.AddChild(_previewTrack);
        eyebrow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        eyebrow.AddChild(UiKit.MakeLabel("PRO STUDIO  /  ERA_PAST", 11, UiKit.Muted));
        content.AddChild(eyebrow);

        _previewTitle = UiKit.MakeLabel("—", 29, UiKit.Ink);
        content.AddChild(_previewTitle);
        _previewCreator = UiKit.MakeLabel("—", 14, UiKit.Muted);
        content.AddChild(_previewCreator);

        var stats = new HBoxContainer();
        stats.AddThemeConstantOverride("separation", 10);
        content.AddChild(stats);
        _previewBpm = AddPreviewStat(stats, "BPM  /  速度", UiKit.Gold, 28, 0.80f);
        _previewMeter = AddPreviewStat(stats, "拍號  /  METER", UiKit.Ink, 22, 0.86f);
        _previewKey = AddPreviewStat(stats, "調性  /  KEY", UiKit.Cyan, 20, 1.25f);
        _previewInstruments = AddPreviewStat(stats, "樂器  /  ENSEMBLE", UiKit.Ink, 16, 1.85f);

        _previewTagline = UiKit.MakeLabel("—", 14, UiKit.Muted, wrap: true);
        _previewTagline.CustomMinimumSize = new Vector2(0, 38);
        content.AddChild(_previewTagline);

        _previewPlay = UiKit.MakeButton(
            "開始演奏   PLAY  ▶", PlaySelectedSong, primary: true, fontSize: 22, accent: UiKit.Gold);
        _previewPlay.CustomMinimumSize = new Vector2(0, 62);
        _previewPlay.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        content.AddChild(_previewPlay);
        return panel;
    }

    private static Label AddPreviewStat(
        HBoxContainer row,
        string caption,
        Color valueColor,
        int valueFontSize,
        float stretchRatio)
    {
        var block = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = stretchRatio,
        };
        block.AddThemeConstantOverride("separation", 0);
        row.AddChild(block);
        block.AddChild(UiKit.MakeLabel(caption, 11, UiKit.Muted));
        Label value = UiKit.MakeLabel("—", valueFontSize, valueColor);
        value.ClipText = true;
        block.AddChild(value);
        return value;
    }

    private static Color SongAccent(int index)
    {
        return (index % 3) switch
        {
            0 => UiKit.Cyan,
            1 => UiKit.Gold,
            _ => new Color(0.74f, 0.66f, 0.98f),
        };
    }

    private void UpdateSongPreview(int index)
    {
        if (_previewCover == null || index < 0 || index >= SongCatalog.All.Count)
            return;

        SongDefinition song = SongCatalog.All[index];
        Color accent = SongAccent(index);
        KeySignature key = KeySignature.FromMajorFifths(song.KeyFifths);
        _previewCover.Configure(song, accent);
        _previewTrack!.Text = $"TRACK {index + 1:00}  /  NOW PREVIEWED";
        _previewTrack.AddThemeColorOverride("font_color", accent);
        _previewTitle!.Text = song.Title;
        _previewCreator!.Text = $"創作者／來源  ·  {song.Creator}";
        _previewBpm!.Text = song.TempoBpm.ToString();
        _previewMeter!.Text = $"{song.BeatsPerMeasure}/4";
        _previewKey!.Text = song.AutoMatchKey ? "AUTO MATCH" : key.Name;
        _previewKey.AddThemeColorOverride("font_color", accent);
        _previewInstruments!.Text = song.Instruments;
        _previewTagline!.Text = song.Tagline;

        if (_previewTween != null && GodotObject.IsInstanceValid(_previewTween))
            _previewTween.Kill();
        _previewCover.Modulate = new Color(1f, 1f, 1f, 0.45f);
        _previewTween = CreateTween();
        _previewTween.SetTrans(Tween.TransitionType.Cubic);
        _previewTween.SetEase(Tween.EaseType.Out);
        _previewTween.TweenProperty(_previewCover, "modulate:a", 1.0f, 0.22);
    }

    private void PlaySelectedSong()
    {
        if (_songSelection >= 0 && _songSelection < SongCatalog.All.Count)
            ShowPast(SongCatalog.All[_songSelection]);
    }

    private void StartFreeImprov()
    {
        foreach (SongDefinition song in SongCatalog.All)
        {
            if (!song.IsImprov)
                continue;
            ShowPast(song);
            return;
        }
    }

    private void AddSongCard(VBoxContainer list, SongDefinition song, int index)
    {
        Color accent = SongAccent(index);
        var card = new Button
        {
            Name = $"SongCard{index + 1:00}",
            Text = "",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.All,
            TooltipText = $"{song.Title}｜{song.Creator}",
        };
        UiKit.StyleSongCard(card, accent);
        list.AddChild(card);
        _songCards.Add(card);

        var content = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        content.AddThemeConstantOverride("separation", 12);
        card.AddChild(content);
        content.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        content.OffsetLeft = 20;
        content.OffsetRight = -20;
        content.OffsetTop = 7;
        content.OffsetBottom = -7;

        Label number = UiKit.MakeLabel($"{index + 1:00}", 28, accent);
        number.CustomMinimumSize = new Vector2(42, 0);
        number.HorizontalAlignment = HorizontalAlignment.Center;
        number.VerticalAlignment = VerticalAlignment.Center;
        number.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        content.AddChild(number);
        content.AddChild(new ColorRect
        {
            Color = new Color(accent, 0.62f),
            CustomMinimumSize = new Vector2(2, 46),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });

        var titles = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        titles.AddThemeConstantOverride("separation", 1);
        content.AddChild(titles);
        Label cardTitle = UiKit.MakeLabel(song.Title, 21, UiKit.Ink);
        cardTitle.ClipText = true;
        titles.AddChild(cardTitle);
        Label cardCreator = UiKit.MakeLabel($"創作者／來源  ·  {song.Creator}", 12, UiKit.Muted);
        cardCreator.ClipText = true;
        titles.AddChild(cardCreator);

        KeySignature key = KeySignature.FromMajorFifths(song.KeyFifths);
        var badges = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        badges.AddThemeConstantOverride("separation", 4);
        content.AddChild(badges);
        var primaryBadges = new HBoxContainer();
        primaryBadges.AddThemeConstantOverride("separation", 6);
        badges.AddChild(primaryBadges);
        AddSongBadge(primaryBadges, $"BPM {song.TempoBpm}", UiKit.Gold, 12, 5);
        AddSongBadge(primaryBadges, song.AutoMatchKey ? "AUTO KEY" : key.Name, UiKit.Cyan, 12, 5);
        AddSongBadge(badges, $"樂器 · {song.Instruments}", accent, 12, 5);

        var go = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        go.AddThemeConstantOverride("separation", 0);
        content.AddChild(go);
        Label arrow = UiKit.MakeLabel("▶", 18, accent);
        arrow.HorizontalAlignment = HorizontalAlignment.Center;
        go.AddChild(arrow);
        Label enter = UiKit.MakeLabel("ENTER", 10, UiKit.Muted);
        enter.HorizontalAlignment = HorizontalAlignment.Center;
        go.AddChild(enter);

        int captured = index;
        card.MouseEntered += () => SelectSong(captured, focus: true, animate: true);
        card.FocusEntered += () =>
        {
            if (_songSelection != captured)
                SelectSong(captured, focus: false, animate: true);
        };
        card.GuiInput += @event =>
        {
            if (@event is not InputEventMouseButton mouse ||
                mouse.ButtonIndex != MouseButton.Left ||
                !mouse.Pressed ||
                !mouse.DoubleClick)
                return;
            SelectSong(captured, focus: true, animate: true);
            ShowPast(song);
            GetViewport().SetInputAsHandled();
        };
    }

    private static void AddSongBadge(BoxContainer parent, string text, Color accent, int fontSize = 13, int padding = 6)
    {
        PanelContainer badge = UiKit.MakePanel(
            new Color(accent, 0.10f), new Color(accent, 0.30f), radius: 8, padding: padding);
        badge.MouseFilter = Control.MouseFilterEnum.Ignore;
        badge.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        badge.AddChild(UiKit.MakeLabel(text, fontSize, accent));
        parent.AddChild(badge);
    }

    private void SelectSong(int index, bool focus, bool animate)
    {
        if (index < 0 || index >= _songCards.Count)
            return;

        int previous = _songSelection;
        if (_songSelection >= 0 && _songSelection < _songCards.Count && _songSelection != index)
            AnimateSongCardOffset(_songCards[_songSelection], selected: false, animate: animate);

        _songSelection = index;
        if (previous != index)
            UpdateSongPreview(index);
        Button card = _songCards[index];
        if (focus)
            card.GrabFocus();
        AnimateSongCardOffset(card, selected: true, animate: animate);
        ScrollSongIntoView(card);
    }

    private void AnimateSongCardOffset(Button card, bool selected, bool animate)
    {
        float targetX = selected ? 10f : 0f;
        if (_songCardOffsetTweens.TryGetValue(card, out Tween? old) && GodotObject.IsInstanceValid(old))
            old.Kill();

        if (!animate)
        {
            Vector2 position = card.Position;
            position.X = targetX;
            card.Position = position;
            return;
        }

        Tween tween = CreateTween();
        tween.SetTrans(Tween.TransitionType.Cubic);
        tween.SetEase(Tween.EaseType.Out);
        tween.TweenProperty(card, "position:x", targetX, 0.16);
        _songCardOffsetTweens[card] = tween;
    }

    private void ScrollSongIntoView(Button card)
    {
        Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(card) || _songScroll == null || !GodotObject.IsInstanceValid(_songScroll))
                return;

            float top = card.GlobalPosition.Y - _songScroll.GlobalPosition.Y + _songScroll.ScrollVertical;
            float bottom = top + card.Size.Y;
            float current = _songScroll.ScrollVertical;
            float viewHeight = _songScroll.Size.Y;
            float target = current;
            if (top < current)
                target = top - 8f;
            else if (bottom > current + viewHeight)
                target = bottom - viewHeight + 8f;
            _songScroll.ScrollVertical = Math.Max(0, (int)MathF.Ceiling(target));
        }).CallDeferred();
    }

    public override void _Input(InputEvent @event)
    {
        if (!_songSelectOpen || _songCards.Count == 0)
            return;
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;

        if (key.Keycode is Key.Enter or Key.KpEnter)
        {
            Control? focusOwner = GetViewport().GuiGetFocusOwner();
            if (focusOwner is Button focusedButton && _songCards.Contains(focusedButton))
            {
                PlaySelectedSong();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        int delta = key.Keycode switch
        {
            Key.Down => 1,
            Key.Up => -1,
            _ => 0,
        };
        if (delta == 0)
            return;

        int next = (_songSelection + delta + _songCards.Count) % _songCards.Count;
        SelectSong(next, focus: true, animate: true);
        GetViewport().SetInputAsHandled();
    }

    private void ShowPast(SongDefinition song)
    {
        ClearScreen();

        var stage = GD.Load<PackedScene>("res://Era_Past/PastStage.tscn").Instantiate<PastStage>();
        stage.Configure(song);
        stage.ExitRequested += ShowSongSelect;
        stage.HomeRequested += ShowHome;
        stage.QuitRequested += QuitGame;
        _screen = stage;
        AddChild(stage);
    }

    private void ShowHarmonicPlot()
    {
        ClearScreen();

        var plot = GD.Load<PackedScene>("res://Tools/HarmonicPlot3D/HarmonicPlot3D.tscn").Instantiate<HarmonicPlot3D>();
        plot.ExitRequested += ShowGameSelect;
        plot.HomeRequested += ShowHome;
        _screen = plot;
        AddChild(plot);
    }

    private static Control NewPage()
    {
        var page = new Control { Name = "Screen" };
        var backdrop = new MenuBackdrop { Name = "Backdrop" };
        page.AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return page;
    }

    private static MarginContainer AddMargins(Control page, int left, int top, int right, int bottom)
    {
        var margin = new MarginContainer();
        page.AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", left);
        margin.AddThemeConstantOverride("margin_top", top);
        margin.AddThemeConstantOverride("margin_right", right);
        margin.AddThemeConstantOverride("margin_bottom", bottom);
        return margin;
    }

    private void PresentPage(Control page)
    {
        ClearScreen();
        _screen = page;
        AddChild(page);
        page.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        page.Modulate = new Color(1f, 1f, 1f, 0f);
        Tween tween = CreateTween();
        tween.SetTrans(Tween.TransitionType.Cubic);
        tween.SetEase(Tween.EaseType.Out);
        tween.TweenProperty(page, "modulate:a", 1.0, 0.24);
    }

    private void ClearScreen()
    {
        if (_screen == null)
            return;
        _screen.QueueFree();
        _screen = null;
        _songSelectOpen = false;
        _songCards.Clear();
        foreach (Tween tween in _songCardOffsetTweens.Values)
        {
            if (GodotObject.IsInstanceValid(tween))
                tween.Kill();
        }
        _songCardOffsetTweens.Clear();
        if (_previewTween != null && GodotObject.IsInstanceValid(_previewTween))
            _previewTween.Kill();
        _previewTween = null;
        _previewCover = null;
        _previewTrack = null;
        _previewTitle = null;
        _previewCreator = null;
        _previewBpm = null;
        _previewMeter = null;
        _previewKey = null;
        _previewInstruments = null;
        _previewTagline = null;
        _previewPlay = null;
        _songScroll = null;
        _songSelection = -1;
    }

    private void QuitGame() => GetTree().Quit();
}
