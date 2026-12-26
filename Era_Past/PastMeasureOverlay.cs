using Godot;
using HarmonicVector.Core;

namespace HarmonicVector.EraPast;

/// <summary>五線譜的演出模式；c 格的用意：彈歌預備下一小節，自由即興清除舊內容。</summary>
public enum MeasureDisplayMode
{
    SongMode,
    FreeImprov,
}

/// <summary>長音跨小節時要顯示連音弧，或改成沒有新頭的純淨延續線。</summary>
public enum TieDisplayMode
{
    TieArc,
    CleanSustain,
}

/// <summary>
/// 定點循環覆蓋：N 個固定格子以 Ring Buffer 寫入，絕不向左平移。
/// 依 m 的通用規則顯示、預先清空 c，並保留 n 空格。
/// </summary>
public partial class PastMeasureOverlay : Node2D
{
    private enum SlotState
    {
        Empty,
        Shown,
        Cleared,
    }

    private readonly List<int> _keySamples = [];
    private readonly HashSet<NoteEvent> _tieContinuations = [];
    private readonly HashSet<NoteEvent> _tieOutgoing = [];

    private MidiInputReceiver? _midi;
    private ScoreDocument? _document;
    private MetronomeClock? _clock;
    private MetronomeClickPlayer? _clickPlayer;
    private Texture2D? _trebleClef;
    private bool _started;
    private bool _metronomeEnabled;
    private bool _autoMatchKey;
    private KeySignature _manualKey = KeySignature.FromMajorFifths(0);
    private KeySignature _displayKey = KeySignature.FromMajorFifths(0);
    private string _lastVoice = "等待演奏";
    private string _lastVector = "樂理座標  —";
    private double _pulseBeat = -10;
    private int _visibleMeasureCount = 2;
    private MeasureDisplayMode _displayMode = MeasureDisplayMode.SongMode;
    private TieDisplayMode _tieDisplayMode = TieDisplayMode.TieArc;

    /// <summary>調號或自動匹配狀態更新時發出，讓外層的按鈕文字跟著更新。</summary>
    public event Action? KeySettingsChanged;

    public bool AutoMatchKey => _autoMatchKey;
    public KeySignature DisplayKey => _displayKey;
    public bool MetronomeEnabled => _metronomeEnabled;
    public bool IsPaused => _clock?.IsPaused ?? false;

    /// <summary>選歌自動套用；按 I 可即時切換。Inspector 亦可調整。</summary>
    [Export] public MeasureDisplayMode DisplayMode
    {
        get => _displayMode;
        set
        {
            if (_displayMode == value)
                return;
            _displayMode = value;
            if (IsInsideTree())
                QueueRedraw();
        }
    }

    /// <summary>預設顯示連音弧；按 T 可切到純淨延續。</summary>
    [Export] public TieDisplayMode TieMode
    {
        get => _tieDisplayMode;
        set
        {
            if (_tieDisplayMode == value)
                return;
            _tieDisplayMode = value;
            if (IsInsideTree())
                QueueRedraw();
        }
    }

    /// <summary>同時顯示的小節數量；可在 Inspector 選 StaffView 調整，或按 1–4 即時切換。</summary>
    [Export(PropertyHint.Range, "1,4,1")]
    public int VisibleMeasureCount
    {
        get => _visibleMeasureCount;
        set
        {
            int clamped = Math.Clamp(value, 1, 4);
            if (_visibleMeasureCount == clamped)
                return;

            _visibleMeasureCount = clamped;
            PruneHiddenTieMarks();
            if (IsInsideTree())
                QueueRedraw();
        }
    }

    public override void _Ready()
    {
        _trebleClef = GD.Load<Texture2D>("res://Era_Past/Art/treble_clef.svg");
    }

    public override void _Process(double delta)
    {
        if (_clock == null || _document == null || _midi == null)
            return;

        if (!_clock.IsRunning)
            return;

        int previous = _clock.MeasureIndex;
        IReadOnlyList<MetronomeTick> ticks = _clock.Advance(delta);
        if (_metronomeEnabled)
        {
            foreach (MetronomeTick tick in ticks)
                _clickPlayer?.PlayTick(tick.IsDownbeat);
        }

        if (_clock.MeasureIndex != previous)
            CommitMeasures(_clock.MeasureIndex);
        QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_clock == null || _document == null || _midi == null)
            return;

        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;

        if (key.Keycode is not (Key.Enter or Key.KpEnter))
            return;
        if (_clock.IsPaused)
            return;

        JumpToMeasure(_clock.MeasureIndex + 1);
        GetViewport().SetInputAsHandled();
    }

    public void Start(
        MidiInputReceiver midi,
        int tempoBpm,
        int beatsPerMeasure,
        string songTitle,
        int initialKeyFifths = 0,
        bool autoMatchKey = false)
    {
        if (_started)
            return;

        _started = true;
        _tieContinuations.Clear();
        _tieOutgoing.Clear();
        _midi = midi;
        _document = new ScoreDocument(songTitle, tempoBpm, beatsPerMeasure);
        _clock = new MetronomeClock(tempoBpm, beatsPerMeasure);
        _manualKey = KeySignature.FromMajorFifths(initialKeyFifths);
        _autoMatchKey = autoMatchKey;
        _displayKey = _autoMatchKey ? KeySignature.EstimateMajor(_keySamples) : _manualKey;

        _clickPlayer = new MetronomeClickPlayer { Name = "MetronomeClick" };
        AddChild(_clickPlayer);

        _midi.NoteStarted += OnNoteStarted;
        _midi.NoteReleased += OnNoteReleased;
    }

    public void SetMetronomeEnabled(bool enabled)
    {
        _metronomeEnabled = enabled;
        if (!enabled)
            _clickPlayer?.StopAll();
    }

    /// <summary>暫停只作用在演奏；畫面仍然可以重畫，恢復後從原地繼續。</summary>
    public void SetPaused(bool paused)
    {
        if (_clock == null)
            return;

        if (paused)
        {
            _clock.Pause();
            _clickPlayer?.StopAll();
        }
        else
        {
            _clock.Resume();
        }
        QueueRedraw();
    }

    public void SetAutoMatchKey(bool enabled)
    {
        if (_autoMatchKey == enabled)
            return;

        _autoMatchKey = enabled;
        if (enabled)
        {
            _displayKey = KeySignature.EstimateMajor(_keySamples);
        }
        else
        {
            // 從目前自動猜到的調開始手動微調，不會突然跳回 C 大調。
            _manualKey = _displayKey;
        }

        KeySettingsChanged?.Invoke();
        QueueRedraw();
    }

    public void CycleKeySignature()
    {
        if (_autoMatchKey)
        {
            _autoMatchKey = false;
            _manualKey = _displayKey;
        }

        int current = _manualKey.Fifths;
        int index = -1;
        for (int i = 0; i < KeySignature.AllMajorFifths.Count; i++)
        {
            if (KeySignature.AllMajorFifths[i] == current)
            {
                index = i;
                break;
            }
        }

        index = (index + 1) % KeySignature.AllMajorFifths.Count;
        _manualKey = KeySignature.FromMajorFifths(KeySignature.AllMajorFifths[index]);
        _displayKey = _manualKey;
        KeySettingsChanged?.Invoke();
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 size = GetViewportRect().Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0.07f, 0.075f, 0.10f));
        DrawRect(new Rect2(0, 0, size.X, 92), new Color(0.09f, 0.10f, 0.14f));

        var layout = StaffLayout.FromViewport(size);
        DrawStaticStaff(layout);
        DrawClef(layout);
        DrawKeySignature(layout);

        if (_document != null && _clock != null)
        {
            DrawVisibleMeasures(layout);
            DrawDurationCursor(layout);
        }

        DrawHud(size);
    }

    private void OnNoteStarted(HeldNote note)
    {
        if (_document == null || _clock == null)
            return;
        if (_clock.IsPaused)
            return;

        var written = _document.BeginNote(note, _clock.BeatInMeasure);
        var point = MusicTheoryCore.MapNote(written, _document.Score.BeatsPerMeasure, EraDepth.Past);

        if (note.Role != InstrumentRole.Rhythm)
        {
            _keySamples.Add(note.MidiPitch);
            if (_autoMatchKey)
            {
                KeySignature matched = KeySignature.EstimateMajor(_keySamples);
                if (matched != _displayKey)
                {
                    _displayKey = matched;
                    KeySettingsChanged?.Invoke();
                }
            }
        }
        _lastVoice = $"{note.DisplayName}   {Describe(note)}";
        _lastVector = $"樂理座標  {point}";
        _pulseBeat = _clock.TotalBeats;
        QueueRedraw();
    }

    private void OnNoteReleased(string instrumentId, int pitch)
    {
        if (_document == null || _clock == null)
            return;

        _document.EndNote(instrumentId, pitch, _clock.BeatInMeasure);
        QueueRedraw();
    }

    private void JumpToMeasure(int measureIndex)
    {
        if (_clock == null)
            return;

        double seconds = measureIndex * (double)_clock.BeatsPerMeasure * 60.0 / _clock.TempoBpm;
        _clock.SeekSeconds(seconds);
        CommitMeasures(measureIndex);
        QueueRedraw();
    }

    private void CommitMeasures(int exclusiveMeasureIndex)
    {
        if (_document == null || _midi == null)
            return;

        var carriedNotes = new Dictionary<(string InstrumentId, int MidiPitch), NoteEvent>();
        foreach (NoteEvent openNote in _document.OpenNotes)
        {
            if (openNote.Role != InstrumentRole.Rhythm)
                carriedNotes[(openNote.InstrumentId, openNote.MidiPitch)] = openNote;
        }

        var sealedMeasures = _document.SealUntil(exclusiveMeasureIndex, _midi.CaptureHeld());
        foreach (NoteEvent openNote in _document.OpenNotes)
        {
            if (openNote.Role != InstrumentRole.Rhythm && openNote.StartBeat == 0 &&
                carriedNotes.TryGetValue(
                    (openNote.InstrumentId, openNote.MidiPitch), out NoteEvent? sourceNote))
            {
                _tieContinuations.Add(openNote);
                _tieOutgoing.Add(sourceNote);
            }
        }

        // 格子變成 n／c 時，它擁有的入弧或出弧標記也一併刪除。
        PruneHiddenTieMarks();
    }

    private void PruneHiddenTieMarks()
    {
        _tieContinuations.RemoveWhere(note => !IsMeasureShown(note.MeasureIndex));
        _tieOutgoing.RemoveWhere(note => !IsMeasureShown(note.MeasureIndex));
    }

    private void DrawStaticStaff(StaffLayout layout)
    {
        var line = new Color(0.86f, 0.82f, 0.74f, 0.28f);
        for (int i = 0; i < 5; i++)
        {
            float y = layout.Bottom - i * layout.LineSpacing;
            DrawLine(new Vector2(layout.Left, y), new Vector2(layout.Right, y), line, 1.5f);
        }

        DrawLine(new Vector2(layout.Left, layout.Top), new Vector2(layout.Left, layout.Bottom), line, 1.5f);
        DrawLine(new Vector2(layout.Right, layout.Top), new Vector2(layout.Right, layout.Bottom), line, 1.5f);

        var bar = new Color(1, 1, 1, 0.08f);
        int beats = _clock?.BeatsPerMeasure ?? 4;
        float slotWidth = layout.MeasureWidth(VisibleMeasureCount);
        var barline = new Color(0.86f, 0.82f, 0.74f, 0.58f);

        for (int slot = 1; slot <= VisibleMeasureCount; slot++)
        {
            float x = layout.NoteLeft + slotWidth * slot;
            DrawLine(new Vector2(x, layout.Top), new Vector2(x, layout.Bottom), barline, 2f);
        }

        for (int slot = 0; slot < VisibleMeasureCount; slot++)
        {
            for (int beat = 1; beat < beats; beat++)
            {
                float x = layout.MeasureX(slot, VisibleMeasureCount, beat, beats);
                DrawLine(new Vector2(x, layout.Top), new Vector2(x, layout.Bottom), bar, 1f);
            }
        }

        DrawPercussionLine(layout, new Color(0.95f, 0.55f, 0.45f, 0.25f));
    }

    private void DrawClef(StaffLayout layout)
    {
        if (_trebleClef == null)
            return;

        // 以五線高度等比例縮放；15.5/24 是圖示中央螺旋在 SVG 內的垂直位置。
        float clefSize = layout.ClefSize;
        float gLineY = layout.Bottom - layout.LineSpacing;
        var rect = new Rect2(
            layout.Left + 8f,
            gLineY - clefSize * (15.5f / 24f),
            clefSize,
            clefSize);
        DrawTextureRect(_trebleClef, rect, false, new Color(1f, 1f, 1f, 0.95f));
    }

    private void DrawKeySignature(StaffLayout layout)
    {
        string autoLabel = _autoMatchKey ? "  ·  自動匹配" : "";
        string text = $"{_displayKey.Name}   {_displayKey.AccidentalSummary}{autoLabel}";
        DrawString(
            layout.Font,
            new Vector2(layout.NoteLeft, layout.Top - 16f),
            text,
            fontSize: 16,
            modulate: new Color(0.96f, 0.82f, 0.52f, 0.92f));
    }

    // m 是從 1 開始的小節編號；C# 的 _clock.MeasureIndex 是從 0 開始的 M = m - 1。
    private int CurrentSlot => (_clock?.MeasureIndex ?? 0) % VisibleMeasureCount;

    private int GetSlotMeasureIndex(int slot, out SlotState state)
    {
        int measureNumber = (_clock?.MeasureIndex ?? 0) + 1;
        int cur = CurrentSlot;

        if (measureNumber < VisibleMeasureCount)
        {
            if (slot <= cur)
            {
                state = SlotState.Shown;
                return slot; // 未填滿第一輪：slot 0..cur 對應小節 1..m
            }
            state = SlotState.Empty;
            return -1;
        }

        if (slot == cur)
        {
            state = SlotState.Shown;
            return measureNumber - 1; // 目前小節 m
        }
        if (cur > 0 && slot == cur - 1)
        {
            state = SlotState.Shown;
            return measureNumber - 2; // 緊鄰的前一小節 m - 1
        }

        state = SlotState.Cleared;
        return -1;
    }

    private bool IsMeasureShown(int measureIndex)
    {
        for (int slot = 0; slot < VisibleMeasureCount; slot++)
        {
            int shownIndex = GetSlotMeasureIndex(slot, out SlotState state);
            if (state == SlotState.Shown && shownIndex == measureIndex)
                return true;
        }
        return false;
    }

    private Measure? GetVisibleMeasure(int measureIndex)
    {
        if (_document == null || measureIndex < 0)
            return null;
        if (measureIndex == _document.Current.Index)
            return _document.Current;
        if (measureIndex > _document.Current.Index)
            return null;

        List<Measure> sealedMeasures = _document.Score.Measures;
        if (measureIndex >= sealedMeasures.Count)
            return null;
        Measure sealedMeasure = sealedMeasures[measureIndex];
        return sealedMeasure.Index == measureIndex ? sealedMeasure : null;
    }

    private void DrawVisibleMeasures(StaffLayout layout)
    {
        if (_document == null || _clock == null)
            return;

        for (int slot = 0; slot < VisibleMeasureCount; slot++)
        {
            int measureIndex = GetSlotMeasureIndex(slot, out SlotState state);
            if (state == SlotState.Cleared)
            {
                DrawClearedSlot(layout, slot);
                continue;
            }
            if (state != SlotState.Shown)
                continue;

            Measure? measure = GetVisibleMeasure(measureIndex);
            if (measure != null)
                DrawMeasure(layout, measure, slot);
        }
    }

    private void DrawClearedSlot(StaffLayout layout, int slot)
    {
        float slotWidth = layout.MeasureWidth(VisibleMeasureCount);
        float centerX = layout.NoteLeft + (slot + 0.5f) * slotWidth;
        string label = DisplayMode == MeasureDisplayMode.SongMode ? "CLEAR · 預備" : "CLEAR";
        DrawString(
            layout.Font,
            new Vector2(centerX - 26f, layout.Bottom - layout.LineSpacing * 1.5f),
            label,
            fontSize: 13,
            modulate: new Color(0.62f, 0.68f, 0.76f, 0.36f));
    }

    private void DrawMeasure(StaffLayout layout, Measure measure, int slot)
    {
        bool isCurrent = _document != null && measure.Index == _document.Current.Index;
        double beatInMeasure = _clock?.BeatInMeasure ?? 0;
        foreach (var track in measure.Tracks)
        {
            foreach (var note in track.Notes)
            {
                double duration = GetDisplayDuration(note);
                float x = layout.MeasureX(slot, VisibleMeasureCount, note.StartBeat, measure.BeatsPerMeasure);
                float age = isCurrent ? (float)(beatInMeasure - note.StartBeat) : 1f;
                float pop = isCurrent ? SmoothStep(Mathf.Clamp(age / 0.12f, 0f, 1f)) : 1f;
                Color tint = note.Role == InstrumentRole.Rhythm
                    ? new Color(1f, 0.62f, 0.48f)
                    : new Color(1f, 0.95f, 0.84f);
                bool isContinuedFromPrev = _tieContinuations.Contains(note);
                bool continuesToNext = _tieOutgoing.Contains(note);
                bool isGrowingAttack = !isContinuedFromPrev && isCurrent &&
                    note.Role != InstrumentRole.Rhythm && _document?.IsHeld(note) == true;
                if (isContinuedFromPrev && TieMode == TieDisplayMode.CleanSustain)
                {
                    DrawSustainContinuation(layout, note, x, tint, duration, slot, measure.BeatsPerMeasure);
                    continue;
                }

                DrawNote(
                    layout, note, x, tint, strength: 1f, pop, duration,
                    slot, measure.BeatsPerMeasure, isContinuedFromPrev);

                if (TieMode == TieDisplayMode.TieArc)
                {
                    if (isContinuedFromPrev && continuesToNext)
                        DrawFullBridgeArc(layout, note, slot);
                    else if (continuesToNext || isGrowingAttack)
                        DrawOutgoingTieArc(layout, note, slot, measure.BeatsPerMeasure, duration);
                    else if (isContinuedFromPrev)
                        DrawIncomingTieArc(layout, note, slot);
                }
            }
        }
    }

    private void DrawSustainContinuation(
        StaffLayout layout,
        NoteEvent note,
        float x,
        Color tint,
        double durationBeats,
        int slot,
        int beatsPerMeasure)
    {
        SpelledPitch spelled = _displayKey.Spell(note.MidiPitch);
        int relative = spelled.StaffStep - MusicTheoryCore.DiatonicStep(64);
        float y = layout.Bottom - relative * (layout.LineSpacing / 2f);
        float endX = layout.MeasureX(
            slot, VisibleMeasureCount, note.StartBeat + durationBeats, beatsPerMeasure);
        DrawLine(new Vector2(x, y), new Vector2(endX, y), new Color(tint.R, tint.G, tint.B, 0.72f), 3f);
    }

    private void DrawIncomingTieArc(StaffLayout layout, NoteEvent note, int slot)
    {
        int relative = _displayKey.Spell(note.MidiPitch).StaffStep - MusicTheoryCore.DiatonicStep(64);
        float noteY = layout.Bottom - relative * (layout.LineSpacing / 2f);
        float slotWidth = layout.MeasureWidth(VisibleMeasureCount);
        float boundaryX = layout.NoteLeft + slot * slotWidth;
        float radius = 14f;
        float baseY = noteY - layout.LineSpacing * 2.4f - 9f;
        // 獨立的後半拱：由新小節左線上的基準點向上拱起，整條都在新小節內。
        DrawArc(
            new Vector2(boundaryX + radius, baseY),
            radius,
            Mathf.Pi,
            Mathf.Tau,
            28,
            new Color(1f, 0.82f, 0.48f, 0.95f),
            2.2f,
            true);
    }

    private void DrawFullBridgeArc(StaffLayout layout, NoteEvent note, int slot)
    {
        int relative = _displayKey.Spell(note.MidiPitch).StaffStep - MusicTheoryCore.DiatonicStep(64);
        float noteY = layout.Bottom - relative * (layout.LineSpacing / 2f);
        float slotWidth = layout.MeasureWidth(VisibleMeasureCount);
        float leftBoundaryX = layout.NoteLeft + slot * slotWidth;
        float rightBoundaryX = leftBoundaryX + slotWidth;
        float baseY = noteY - layout.LineSpacing * 2.4f - 9f;
        float sagitta = Mathf.Min(30f, slotWidth * 0.16f);
        float arcRadius = (slotWidth * slotWidth + 4f * sagitta * sagitta) / (8f * sagitta);
        Vector2 center = new((leftBoundaryX + rightBoundaryX) / 2f, baseY + arcRadius - sagitta);
        float startAngle = Mathf.Atan2(baseY - center.Y, leftBoundaryX - center.X);
        float endAngle = Mathf.Atan2(baseY - center.Y, rightBoundaryX - center.X);
        DrawArc(
            center,
            arcRadius,
            startAngle,
            endAngle,
            36,
            new Color(1f, 0.82f, 0.48f, 0.95f),
            2.2f,
            true);
    }

    private void DrawOutgoingTieArc(
        StaffLayout layout,
        NoteEvent note,
        int slot,
        int beatsPerMeasure,
        double durationBeats)
    {
        int relative = _displayKey.Spell(note.MidiPitch).StaffStep - MusicTheoryCore.DiatonicStep(64);
        float noteY = layout.Bottom - relative * (layout.LineSpacing / 2f);
        float headX = layout.MeasureX(slot, VisibleMeasureCount, note.StartBeat, beatsPerMeasure);
        float startX = headX + 9f; // 從前音符頭的右上方起弧
        float endX = layout.MeasureX(
            slot, VisibleMeasureCount, note.StartBeat + durationBeats, beatsPerMeasure);
        float startY = noteY - layout.LineSpacing * 2.4f - 9f;
        float dx = endX - startX;
        if (dx <= 1f)
            return;

        // 獨立的前半拱：起點與右線上的終點同高，sagitta 最多 14 px。
        float sagitta = Mathf.Min(14f, dx * 0.25f);
        float arcRadius = (dx * dx + 4f * sagitta * sagitta) / (8f * sagitta);
        Vector2 center = new(startX + dx / 2f, startY + arcRadius - sagitta);
        float startAngle = Mathf.Atan2(startY - center.Y, startX - center.X);
        float endAngle = Mathf.Atan2(startY - center.Y, endX - center.X);
        DrawArc(
            center,
            arcRadius,
            startAngle,
            endAngle,
            32,
            new Color(1f, 0.82f, 0.48f, 0.95f),
            2.2f,
            true);
    }

    private void DrawNote(
        StaffLayout layout,
        NoteEvent note,
        float x,
        Color tint,
        float strength,
        float pop,
        double durationBeats,
        int slot,
        int beatsPerMeasure,
        bool isTieContinuation)
    {
        if (note.Role == InstrumentRole.Rhythm)
        {
            DrawDrum(layout, note, x, tint, strength, pop);
            return;
        }

        SpelledPitch spelled = _displayKey.Spell(note.MidiPitch);
        int relative = spelled.StaffStep - MusicTheoryCore.DiatonicStep(64);
        float y = layout.Bottom - relative * (layout.LineSpacing / 2f);
        DrawLedgerLines(layout, x, relative);

        float radius = (6.5f + note.Velocity / 127f * 2.5f) * Mathf.Lerp(0.35f, 1f, pop);
        var head = new Color(tint.R, tint.G, tint.B, strength);
        if (isTieContinuation)
        {
            DrawCircle(new Vector2(x, y), radius, new Color(head.R, head.G, head.B, 0.18f * strength));
            DrawArc(new Vector2(x, y), radius, 0, Mathf.Tau, 28, head, 1.8f, true);
        }
        else
        {
            DrawCircle(new Vector2(x, y), radius, head);
        }

        // 時值尾巴直接對應五線譜上的橫向長度：按得越久，尾巴和游標方框越長。
        float endX = layout.MeasureX(
            slot,
            VisibleMeasureCount,
            note.StartBeat + durationBeats,
            beatsPerMeasure);
        float tailStart = x + radius;
        if (endX > tailStart + 0.5f)
        {
            var tail = new Color(head.R, head.G, head.B, 0.48f * strength);
            DrawLine(new Vector2(tailStart, y), new Vector2(endX, y), tail, 3f);
            DrawLine(new Vector2(endX, y - 4f), new Vector2(endX, y + 4f), tail, 2f);
        }
        DrawLine(new Vector2(x + radius - 0.5f, y), new Vector2(x + radius - 0.5f, y - layout.LineSpacing * 2.4f), head, 1.6f);

        int keyAccidental = _displayKey.AccidentalForLetter(spelled.LetterIndex);
        if (!isTieContinuation && spelled.Accidental != keyAccidental)
        {
            string glyph = spelled.Accidental switch
            {
                1 => "♯",
                -1 => "♭",
                _ => "♮",
            };
            DrawString(layout.Font, new Vector2(x - 17f, y + 5f), glyph, fontSize: 16, modulate: head);
        }
    }

    private void DrawDrum(StaffLayout layout, NoteEvent note, float x, Color tint, float strength, float pop)
    {
        float y = layout.DrumY(note.MidiPitch);
        float arm = 6.5f * Mathf.Lerp(0.4f, 1f, pop);
        var ink = new Color(tint.R, tint.G, tint.B, strength);
        DrawLine(new Vector2(x - arm, y - arm), new Vector2(x + arm, y + arm), ink, 2.2f);
        DrawLine(new Vector2(x - arm, y + arm), new Vector2(x + arm, y - arm), ink, 2.2f);
    }

    private void DrawLedgerLines(StaffLayout layout, float x, int relative)
    {
        var line = new Color(0.9f, 0.86f, 0.78f, 0.75f);
        for (int step = -2; step >= relative; step -= 2)
            DrawLedger(layout, x, step, line);
        for (int step = 10; step <= relative; step += 2)
            DrawLedger(layout, x, step, line);
    }

    private void DrawLedger(StaffLayout layout, float x, int relativeStep, Color line)
    {
        float y = layout.Bottom - relativeStep * (layout.LineSpacing / 2f);
        DrawLine(new Vector2(x - 14f, y), new Vector2(x + 14f, y), line, 1.4f);
    }

    private void DrawPercussionLine(StaffLayout layout, Color color)
    {
        DrawLine(new Vector2(layout.Left, layout.DrumLine), new Vector2(layout.Right, layout.DrumLine), color, 1.4f);
    }

    private double GetDisplayDuration(NoteEvent note)
    {
        double duration = note.DurationBeats;
        if (_clock != null && _document != null && _document.IsHeld(note))
        {
            double held = _clock.BeatInMeasure - note.StartBeat;
            duration = Math.Max(duration, Math.Clamp(held, 0, _clock.BeatsPerMeasure));
        }
        return duration;
    }

    /// <summary>
    /// 每個目前正在發聲的音符各自有一條時值進度條。舊版只記住一顆 _focusNote 並畫 32px 高方框；
    /// 現在掃描 Current.Tracks，所有按住／仍在時值內的音符都會各自畫在它的五線譜高度下方。
    /// </summary>
    private void DrawDurationCursor(StaffLayout layout)
    {
        if (_document == null || _clock == null)
            return;

        int slot = CurrentSlot;
        double beat = _clock.BeatInMeasure;
        foreach (Track track in _document.Current.Tracks)
        {
            foreach (NoteEvent note in track.Notes)
            {
                if (note.Role == InstrumentRole.Rhythm)
                    continue;

                bool held = _document.IsHeld(note);
                double duration = GetDisplayDuration(note);
                if (!held && beat >= note.StartBeat + duration)
                    continue;

                DrawPerNoteDurationBar(layout, note, slot, duration, held, beat);
            }
        }
    }

    private void DrawPerNoteDurationBar(
        StaffLayout layout,
        NoteEvent note,
        int slot,
        double durationBeats,
        bool held,
        double beatInMeasure)
    {
        SpelledPitch spelled = _displayKey.Spell(note.MidiPitch);
        int relative = spelled.StaffStep - MusicTheoryCore.DiatonicStep(64);
        float noteY = layout.Bottom - relative * (layout.LineSpacing / 2f);

        // 與 DrawNote 相同的音符頭大小：光標只佔單一音符的薄度，不再框住整格。
        float age = (float)(beatInMeasure - note.StartBeat);
        float pop = SmoothStep(Mathf.Clamp(age / 0.12f, 0f, 1f));
        float radius = (6.5f + note.Velocity / 127f * 2.5f) * Mathf.Lerp(0.35f, 1f, pop);
        float barHeight = Mathf.Clamp(radius, 6.5f, 9f);
        float barY = noteY + radius + barHeight * 0.5f + 3f;

        int beatsPerMeasure = _clock!.BeatsPerMeasure;
        float x0 = layout.MeasureX(slot, VisibleMeasureCount, note.StartBeat, beatsPerMeasure);
        float x1 = layout.MeasureX(
            slot, VisibleMeasureCount, note.StartBeat + durationBeats, beatsPerMeasure);
        float xNow = layout.MeasureX(
            slot,
            VisibleMeasureCount,
            Math.Clamp(beatInMeasure, note.StartBeat, note.StartBeat + durationBeats),
            beatsPerMeasure);

        Color accent = held
            ? new Color(0.22f, 0.74f, 0.97f)
            : new Color(1.0f, 0.82f, 0.52f);
        float half = barHeight * 0.5f;
        Color track = new(accent.R, accent.G, accent.B, held ? 0.24f : 0.16f);
        Color fill = new(accent.R, accent.G, accent.B, held ? 0.96f : 0.65f);

        // 軌道 = 完整時值；亮色 = 已演奏進度。圓頭 caps 用圓形收邊。
        DrawLine(new Vector2(x0, barY), new Vector2(x1, barY), track, barHeight, true);
        DrawCircle(new Vector2(x0, barY), half, track);
        DrawCircle(new Vector2(x1, barY), half, track);

        if (xNow > x0 + 0.5f)
            DrawLine(new Vector2(x0, barY), new Vector2(xNow, barY), fill, barHeight, true);
        DrawCircle(new Vector2(x0, barY), half, fill);
        DrawCircle(new Vector2(xNow, barY), half, fill);
    }

    private void DrawHud(Vector2 size)
    {
        Font font = ThemeDB.FallbackFont;
        int measure = _clock?.MeasureIndex + 1 ?? 1;
        int beatsPerMeasure = _clock?.BeatsPerMeasure ?? 4;
        double beatInMeasure = _clock?.BeatInMeasure ?? 0;
        int beatNumber = Math.Min(beatsPerMeasure, (int)Math.Floor(beatInMeasure) + 1);
        double measureProgress = beatInMeasure / beatsPerMeasure * 100.0;
        string midiMode = _midi?.ForceMidiToDrums == true ? "MIDI 全部視為電爵士鼓" : "MIDI 自動分軌（第 10 軌為鼓）";
        int octave = _midi?.PianoOctaveOffset ?? 0;
        string octaveLabel = octave > 0 ? "+" + octave : octave.ToString();
        string songTitle = _document?.Score.Title ?? "等待演奏";
        string clockState = _clock?.IsPaused == true ? "  ·  已暫停" : "";
        string displayModeLabel = DisplayMode == MeasureDisplayMode.SongMode
            ? "彈歌模式"
            : "自由即興模式";
        string tieModeLabel = TieMode == TieDisplayMode.TieArc
            ? "連音弧線模式"
            : "純淨延續模式";

        DrawString(font, new Vector2(28, 34), "HarmonicVector", fontSize: 22, modulate: new Color(0.96f, 0.91f, 0.82f));
        DrawString(font, new Vector2(28, 58), $"過去  ·  靜態五線譜  ·  {songTitle}", fontSize: 14, modulate: new Color(0.75f, 0.78f, 0.84f));
        DrawString(
            font,
            new Vector2(28, 92),
            $"第 {measure} 小節  ·  第 {beatNumber} 拍 / {beatsPerMeasure}  ·  小節進度 {measureProgress:0}%  ·  同時顯示 {VisibleMeasureCount} 小節  ·  已演奏 {FormatElapsed(_clock?.ElapsedSeconds ?? 0)}{clockState}",
            fontSize: 16,
            modulate: new Color(0.96f, 0.91f, 0.82f, 0.92f));
        DrawString(
            font,
            new Vector2(28, 116),
            $"{displayModeLabel}  ·  跨小節：{tieModeLabel}",
            fontSize: 15,
            modulate: new Color(0.96f, 0.82f, 0.52f, 0.94f));

        DrawString(font, new Vector2(28, size.Y - 102), _lastVoice, fontSize: 20, modulate: new Color(1f, 0.95f, 0.86f));
        DrawString(font, new Vector2(28, size.Y - 76), _lastVector, fontSize: 15, modulate: new Color(0.72f, 0.84f, 0.82f));

        float pulse = 0f;
        if (_clock != null)
            pulse = Mathf.Clamp(1f - (float)(_clock.TotalBeats - _pulseBeat) / 0.35f, 0f, 1f);
        if (pulse > 0f)
            DrawCircle(new Vector2(size.X - 48, size.Y - 64), 10f + (1f - pulse) * 16f, new Color(1f, 0.9f, 0.7f, pulse * 0.35f));

        var hint = new Color(0.62f, 0.66f, 0.72f);
        DrawString(font, new Vector2(28, size.Y - 48), $"鋼琴  A W S E D F O G Y H U J K     八度 {octaveLabel}（Z / X）     Enter 覆蓋下一小節", fontSize: 14, modulate: hint);
        DrawString(font, new Vector2(28, size.Y - 24), $"1–4 小節數  ·  5–6 鼓  ·  {midiMode}（Tab）  ·  I 模式  ·  T 連音  ·  M 節拍聲  ·  Esc 暫停", fontSize: 14, modulate: hint);
    }

    private static string FormatElapsed(double seconds)
    {
        TimeSpan span = TimeSpan.FromSeconds(Math.Max(0, seconds));
        int tenths = span.Milliseconds / 100;
        return $"{(int)span.TotalMinutes:00}:{span.Seconds:00}.{tenths}";
    }

    private string Describe(HeldNote note)
    {
        if (note.Role == InstrumentRole.Rhythm)
            return note.MidiPitch switch
            {
                35 or 36 => "大鼓 Kick",
                38 or 40 => "軍鼓 Snare",
                42 => "閉合 Hi-Hat",
                46 => "開放 Hi-Hat",
                45 or 47 or 48 or 50 => "筒鼓 Tom",
                49 or 57 => "碎音鈸 Crash",
                _ => "打擊 " + note.MidiPitch,
            };

        return _displayKey.Spell(note.MidiPitch).Name;
    }

    private static float SmoothStep(float t) => t * t * (3f - 2f * t);

    private readonly struct StaffLayout
    {
        public float Left { get; init; }
        public float Right { get; init; }
        public float Width { get; init; }
        public float Bottom { get; init; }
        public float Top { get; init; }
        public float LineSpacing { get; init; }
        public float StaffTop { get; init; }
        public float StaffHeight { get; init; }
        public float DrumLine { get; init; }
        public Font Font { get; init; }

        public float ClefSize => (Bottom - Top) * 1.5f;
        public float NoteLeft => Left + ClefSize + 4f;
        public float NoteWidth => Math.Max(1f, Right - NoteLeft);

        public float MeasureWidth(int visibleMeasureCount) =>
            NoteWidth / Math.Max(1, visibleMeasureCount);

        public float MeasureX(
            int slot,
            int visibleMeasureCount,
            double beatInMeasure,
            int beatsPerMeasure)
        {
            float slotWidth = MeasureWidth(visibleMeasureCount);
            float normalized = (float)(beatInMeasure / Math.Max(1, beatsPerMeasure));
            return NoteLeft
                + slot * slotWidth
                + slotWidth * Mathf.Clamp(normalized, 0f, 1f);
        }

        public float DrumY(int midiPitch)
        {
            float lane = midiPitch switch
            {
                35 or 36 => 18f,
                38 or 40 => 0f,
                42 or 46 => -16f,
                45 or 47 or 48 or 50 => 8f,
                _ => -28f,
            };
            return DrumLine + lane;
        }

        public static StaffLayout FromViewport(Vector2 size)
        {
            float left = 72f;
            float right = size.X - 72f;
            float spacing = 18f;
            float bottom = size.Y * 0.46f;
            return new StaffLayout
            {
                Left = left,
                Right = right,
                Width = Math.Max(1f, right - left),
                Bottom = bottom,
                Top = bottom - spacing * 4f,
                LineSpacing = spacing,
                StaffTop = bottom - spacing * 4f - 36f,
                StaffHeight = spacing * 4f + 120f,
                DrumLine = bottom + 150f,
                Font = ThemeDB.FallbackFont,
            };
        }
    }
}
