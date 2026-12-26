using Godot;
using HarmonicVector.App;
using HarmonicVector.Core;

namespace HarmonicVector.EraPast;

/// <summary>
/// 過去時代的場景根節點。把輸入、節拍器、歌曲時間、暫停與五線譜畫面接在一起。
/// 它不負責主頁；離開演奏時只發出事件，由 App/PlatformShell 決定去哪裡。
/// </summary>
public partial class PastStage : Node2D
{
    [Export] public int TempoBpm { get; set; } = 96;
    [Export] public int BeatsPerMeasure { get; set; } = 4;
    [Export] public string SongTitle { get; set; } = "位於過去的現在與未來";

    public event Action? ExitRequested;
    public event Action? HomeRequested;
    public event Action? QuitRequested;

    private MidiInputReceiver _midi = null!;
    private PastMeasureOverlay _staff = null!;
    private AudioStreamPlayer _songAudio = null!;
    private PianoSynthPlayer _pianoSynth = null!;
    private Button _pauseButton = null!;
    private Button _metronomeButton = null!;
    private Button _keyButton = null!;
    private Button _autoButton = null!;
    private Control _pauseMenu = null!;
    private bool _paused;
    private bool _metronomeEnabled = true;
    private int _initialKeyFifths;
    private bool _initialAutoKey;
    private MeasureDisplayMode _initialDisplayMode = MeasureDisplayMode.SongMode;

    /// <summary>由 PlatformShell 在 AddChild 之前呼叫。單獨執行 PastStage.tscn 仍可用預設值。</summary>
    public void Configure(SongDefinition song)
    {
        SongTitle = song.Title;
        TempoBpm = song.TempoBpm;
        BeatsPerMeasure = song.BeatsPerMeasure;
        _initialKeyFifths = song.KeyFifths;
        _initialAutoKey = song.AutoMatchKey;
        _initialDisplayMode = song.IsImprov
            ? MeasureDisplayMode.FreeImprov
            : MeasureDisplayMode.SongMode;
    }

    public override void _Ready()
    {
        _midi = GetNode<MidiInputReceiver>("MidiInput");
        _staff = GetNode<PastMeasureOverlay>("StaffView");

        _midi.Register(new ElectricPiano());
        _midi.Register(new ElectricJazzDrums());

        // 未來的歌曲音頻放在這個播放器。暫停時用 StreamPaused 與時鐘一起停住。
        _songAudio = new AudioStreamPlayer { Name = "SongAudio" };
        AddChild(_songAudio);
        _pianoSynth = new PianoSynthPlayer { Name = "PianoSynth" };
        AddChild(_pianoSynth);
        _midi.NoteStarted += OnNoteStartedForAudio;

        _staff.Start(
            _midi,
            TempoBpm,
            BeatsPerMeasure,
            SongTitle,
            _initialKeyFifths,
            _initialAutoKey);
        _staff.DisplayMode = _initialDisplayMode;
        _staff.SetMetronomeEnabled(_metronomeEnabled);
        _staff.KeySettingsChanged += RefreshKeyButtons;

        BuildPerformanceUi();
        RefreshControlLabels();
        SetProcessInput(true);
    }

    public override void _ExitTree()
    {
        _midi.NoteStarted -= OnNoteStartedForAudio;
        _staff.KeySettingsChanged -= RefreshKeyButtons;
    }

    private void OnNoteStartedForAudio(HeldNote note)
    {
        if (!_paused && note.Role == InstrumentRole.Melody)
            _pianoSynth.PlayNote(note.MidiPitch);
    }

    private void BuildPerformanceUi()
    {
        var layer = new CanvasLayer { Name = "PerformanceUi", Layer = 10 };
        AddChild(layer);

        var hud = new Control { Name = "Hud", MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(hud);
        hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var toolbar = new HBoxContainer { Name = "Toolbar" };
        toolbar.Alignment = BoxContainer.AlignmentMode.End;
        toolbar.AddThemeConstantOverride("separation", 8);
        hud.AddChild(toolbar);
        toolbar.AnchorLeft = 1f;
        toolbar.AnchorRight = 1f;
        toolbar.AnchorTop = 0f;
        toolbar.AnchorBottom = 0f;
        toolbar.OffsetLeft = -760f;
        toolbar.OffsetRight = -26f;
        toolbar.OffsetTop = 20f;
        toolbar.OffsetBottom = 64f;

        _pauseButton = UiKit.MakeButton("暫停  Esc", TogglePause, fontSize: 14, compact: true);
        _pauseButton.CustomMinimumSize = new Vector2(120f, 40f);
        toolbar.AddChild(_pauseButton);

        _metronomeButton = UiKit.MakeButton("節拍聲：關  M", ToggleMetronome, fontSize: 14, compact: true);
        _metronomeButton.CustomMinimumSize = new Vector2(160f, 40f);
        _metronomeButton.TooltipText = "只控制滴答聲；歌曲時間照常前進。";
        toolbar.AddChild(_metronomeButton);

        _keyButton = UiKit.MakeButton("調號：C 大調", CycleKeySignature, fontSize: 14, compact: true);
        _keyButton.CustomMinimumSize = new Vector2(230f, 40f);
        _keyButton.TooltipText = "按一下切換到五度圈的下一個大調。";
        toolbar.AddChild(_keyButton);

        _autoButton = UiKit.MakeButton("自動匹配：關", ToggleAutoKey, fontSize: 14, compact: true);
        _autoButton.CustomMinimumSize = new Vector2(150f, 40f);
        _autoButton.TooltipText = "依已演奏的音符，自動估計最合適的大調調號。";
        toolbar.AddChild(_autoButton);

        _pauseMenu = new Control { Name = "PauseMenu", Visible = false };
        hud.AddChild(_pauseMenu);
        _pauseMenu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        ColorRect shade = UiKit.MakeFullRect(new Color(0.015f, 0.022f, 0.045f, 0.82f));
        shade.MouseFilter = Control.MouseFilterEnum.Stop;
        _pauseMenu.AddChild(shade);

        var center = new CenterContainer();
        _pauseMenu.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        PanelContainer panel = UiKit.MakePanel(
            new Color(0.075f, 0.095f, 0.145f, 0.99f),
            new Color(UiKit.Gold, 0.5f),
            radius: 24,
            padding: 34);
        panel.CustomMinimumSize = new Vector2(490f, 0f);
        center.AddChild(panel);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 12);
        panel.AddChild(content);
        content.AddChild(UiKit.MakeLabel("PAUSED  /  演奏暫停", 13, UiKit.Gold));
        content.AddChild(UiKit.MakeLabel("已暫停", 40));
        content.AddChild(UiKit.MakeLabel(
            $"《{SongTitle}》\n歌曲時間、節拍器與未來的歌曲音頻，都會停在原地。\n按「繼續演奏」由這裡接上。",
            16,
            UiKit.Muted,
            wrap: true));
        content.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        content.AddChild(UiKit.MakeButton("繼續演奏  Esc", TogglePause, primary: true, fontSize: 18));
        content.AddChild(UiKit.MakeButton("回到主頁", () => HomeRequested?.Invoke(), fontSize: 16));
        content.AddChild(UiKit.MakeButton("重新選歌", () => ExitRequested?.Invoke(), fontSize: 16));
        Button quit = UiKit.MakeButton("退出遊戲", () => QuitRequested?.Invoke(), fontSize: 15, compact: true);
        content.AddChild(quit);
        DisableButtonFocus(layer);
    }

    private static void DisableButtonFocus(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is BaseButton button)
                button.FocusMode = Control.FocusModeEnum.None;
            DisableButtonFocus(child);
        }
    }

    private void RefreshKeyButtons()
    {
        _keyButton.Text = $"調號：{_staff.DisplayKey.Name}";
        _autoButton.Text = $"自動匹配：{(_staff.AutoMatchKey ? "開" : "關")}";
    }

    private void RefreshControlLabels()
    {
        _metronomeButton.Text = $"節拍聲：{(_metronomeEnabled ? "開" : "關")}  M";
        _pauseButton.Text = _paused ? "繼續  Esc" : "暫停  Esc";
        RefreshKeyButtons();
    }

    private void TogglePause() => SetPaused(!_paused);

    private void SetPaused(bool paused)
    {
        if (_paused == paused)
            return;

        _paused = paused;
        _staff.SetPaused(paused);
        _songAudio.StreamPaused = paused;
        _pauseMenu.Visible = paused;
        RefreshControlLabels();
    }

    private void ToggleMetronome()
    {
        _metronomeEnabled = !_metronomeEnabled;
        _staff.SetMetronomeEnabled(_metronomeEnabled);
        RefreshControlLabels();
    }

    private void ToggleAutoKey()
    {
        _staff.SetAutoMatchKey(!_staff.AutoMatchKey);
        RefreshKeyButtons();
    }

    private void CycleKeySignature()
    {
        _staff.CycleKeySignature();
        RefreshKeyButtons();
    }

    // 用 _Input 而不是 _UnhandledInput：按過工具列按鈕後，Button 會持有焦點，
    // Esc／M 可能被 GUI 先消化。演奏中沒有文字輸入，所以這裡先接住這兩個鍵最可靠。
    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;

        if (key.Keycode is Key.Key1 or Key.Key2 or Key.Key3 or Key.Key4)
        {
            _staff.VisibleMeasureCount = key.Keycode switch
            {
                Key.Key1 => 1,
                Key.Key2 => 2,
                Key.Key3 => 3,
                _ => 4,
            };
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.I)
        {
            _staff.DisplayMode = _staff.DisplayMode == MeasureDisplayMode.SongMode
                ? MeasureDisplayMode.FreeImprov
                : MeasureDisplayMode.SongMode;
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.T)
        {
            _staff.TieMode = _staff.TieMode == TieDisplayMode.TieArc
                ? TieDisplayMode.CleanSustain
                : TieDisplayMode.TieArc;
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Escape)
        {
            TogglePause();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.M)
        {
            ToggleMetronome();
            GetViewport().SetInputAsHandled();
        }
    }
}
