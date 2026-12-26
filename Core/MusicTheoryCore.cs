using System.Globalization;

namespace HarmonicVector.Core;

/// <summary>
/// 三維樂理座標。X 是時間（以小節為單位），Y 是相對中央 C 的音高（八度），
/// Z 是層次（過去時代每一層覆蓋一層，未來時代再加時代深度）。
/// 這是 Core 自己的數學型別，不引用任何 Godot 節點或 Godot.Vector3。
/// </summary>
public readonly struct TheoryVector3 : IEquatable<TheoryVector3>
{
    public float X { get; }
    public float Y { get; }
    public float Z { get; }

    public TheoryVector3(float x, float y, float z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public bool Equals(TheoryVector3 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);

    public override bool Equals(object? obj) => obj is TheoryVector3 other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(X, Y, Z);

    public override string ToString() => $"({X:0.00}, {Y:0.00}, {Z:0.00})";
}

/// <summary>三個時代在 Z 軸上的分隔，避免過去的覆蓋層與未來的軌道擠在一起。</summary>
public static class EraDepth
{
    public const float Past = 0f;
    public const float Present = 1000f;
    public const float Future = 2000f;
}

public enum InstrumentRole
{
    Melody = 0,
    Harmony = 1,
    Rhythm = 2,
    Texture = 3,
}

/// <summary>一顆已經量化進小節的音符。多個樂器用不同的 Track 疊在同一小節。</summary>
public sealed class NoteEvent
{
    public required string InstrumentId { get; init; }
    public InstrumentRole Role { get; init; }
    public int MidiPitch { get; init; }
    public int Velocity { get; init; }
    public int Channel { get; init; }
    public double StartBeat { get; set; }
    public double DurationBeats { get; set; }
    public int MeasureIndex { get; init; }
    public int LayerIndex { get; init; }
}

/// <summary>尚未寫進樂譜、仍按住的輸入。鼓是一次性的，不會跨小節延續。</summary>
public sealed class HeldNote
{
    public required string InstrumentId { get; init; }
    public required string DisplayName { get; init; }
    public InstrumentRole Role { get; init; }
    public bool IsOneShot { get; init; }
    public double DefaultDurationBeats { get; init; }
    public int MidiPitch { get; init; }
    public int Velocity { get; init; }
    public int Channel { get; init; }
}

public sealed class Track
{
    public required string InstrumentId { get; init; }
    public required string DisplayName { get; init; }
    public InstrumentRole Role { get; init; }
    public List<NoteEvent> Notes { get; } = [];
}

public sealed class Measure
{
    public int Index { get; init; }
    public int BeatsPerMeasure { get; init; }
    public int LayerIndex { get; init; }
    public List<Track> Tracks { get; } = [];

    public IEnumerable<NoteEvent> AllNotes => Tracks.SelectMany(track => track.Notes);

    public Track GetOrCreateTrack(string instrumentId, string displayName, InstrumentRole role)
    {
        foreach (var track in Tracks)
        {
            if (track.InstrumentId == instrumentId)
                return track;
        }

        var created = new Track
        {
            InstrumentId = instrumentId,
            DisplayName = displayName,
            Role = role,
        };
        Tracks.Add(created);
        return created;
    }
}

/// <summary>
/// 統一樂譜。過去、現在、未來讀寫同一份結構；
/// <see cref="AncestorScoreId"/> 用來把三個時代的作品串成一條譜系。
/// </summary>
public sealed class Score
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public int TempoBpm { get; set; }
    public int BeatsPerMeasure { get; set; } = 4;
    public string Era { get; set; } = "Past";
    public string? AncestorScoreId { get; set; }
    public List<Measure> Measures { get; } = [];
}

/// <summary>節拍器經過一拍時輸出的純資料，不帶任何 Godot 型別。</summary>
public readonly record struct MetronomeTick(int BeatIndex, int MeasureIndex, int BeatInMeasure, bool IsDownbeat);

/// <summary>
/// 以音樂時間（不是畫面幀）推進的節拍器與演奏時鐘。
/// 畫面每幀把 delta 秒數餵進來；暫停時 Advance 不推進。
/// 是否發出滴答聲由畫面層決定，這個 Core 型別只輸出拍點資料。
/// </summary>
public sealed class MetronomeClock
{
    public int TempoBpm { get; }
    public int BeatsPerMeasure { get; }
    public double ElapsedSeconds { get; private set; }
    public bool IsRunning { get; private set; } = true;
    public bool IsPaused => !IsRunning;

    public MetronomeClock(int tempoBpm, int beatsPerMeasure)
    {
        TempoBpm = Math.Max(1, tempoBpm);
        BeatsPerMeasure = Math.Max(1, beatsPerMeasure);
    }

    public double TotalBeats => ElapsedSeconds * TempoBpm / 60.0;

    public int MeasureIndex => Math.Max(0, (int)Math.Floor(TotalBeats / BeatsPerMeasure));

    public double BeatInMeasure
    {
        get
        {
            double beat = TotalBeats - MeasureIndex * (double)BeatsPerMeasure;
            if (beat < 0)
                return 0;
            if (beat >= BeatsPerMeasure)
                return BeatsPerMeasure - 0.0001;
            return beat;
        }
    }

    /// <summary>
    /// 只把伴奏、節拍器與歌曲時間一起推進 delta 秒。
    /// 回傳這個區間內跨過的拍點（包含起點的那一拍）；暫停時不推進也不輸出拍點。
    /// </summary>
    public IReadOnlyList<MetronomeTick> Advance(double deltaSeconds)
    {
        if (!IsRunning || deltaSeconds <= 0)
            return Array.Empty<MetronomeTick>();

        double before = TotalBeats;
        ElapsedSeconds += deltaSeconds;
        double after = TotalBeats;

        int firstBeat = (int)Math.Ceiling(before - 0.000000001);
        int endBeat = (int)Math.Ceiling(after - 0.000000001);
        if (endBeat <= firstBeat)
            return Array.Empty<MetronomeTick>();

        var ticks = new List<MetronomeTick>(endBeat - firstBeat);
        for (int beat = firstBeat; beat < endBeat; beat++)
        {
            int measure = beat / BeatsPerMeasure;
            int beatInMeasure = beat % BeatsPerMeasure;
            ticks.Add(new MetronomeTick(beat, measure, beatInMeasure, beatInMeasure == 0));
        }

        return ticks;
    }

    public void Pause() => IsRunning = false;

    public void Resume() => IsRunning = true;

    public void SeekSeconds(double seconds) => ElapsedSeconds = Math.Max(0, seconds);
}

/// <summary>正在演奏、尚未封存的樂譜工作階段。</summary>
public sealed class ScoreDocument
{
    private readonly Dictionary<(string InstrumentId, int Pitch), NoteEvent> _open = [];

    public Score Score { get; }
    public Measure Current { get; private set; }
    public int DivisionsPerBeat { get; }
    public IReadOnlyCollection<NoteEvent> OpenNotes => _open.Values;

    public ScoreDocument(string title, int tempoBpm, int beatsPerMeasure, int divisionsPerBeat = 4)
    {
        DivisionsPerBeat = Math.Max(1, divisionsPerBeat);
        Score = new Score
        {
            Id = "score-past-001",
            Title = title,
            TempoBpm = tempoBpm,
            BeatsPerMeasure = beatsPerMeasure,
            Era = "Past",
        };
        Current = CreateMeasure(0);
    }

    public NoteEvent BeginNote(HeldNote input, double beatInMeasure)
    {
        EndNote(input.InstrumentId, input.MidiPitch, beatInMeasure);

        double start = MusicTheoryCore.QuantizeBeat(beatInMeasure, DivisionsPerBeat);
        double lastStart = Math.Max(0, Score.BeatsPerMeasure - (1.0 / DivisionsPerBeat));
        start = Math.Clamp(start, 0, lastStart);

        var track = Current.GetOrCreateTrack(input.InstrumentId, input.DisplayName, input.Role);
        var note = new NoteEvent
        {
            InstrumentId = input.InstrumentId,
            Role = input.Role,
            MidiPitch = input.MidiPitch,
            Velocity = input.Velocity,
            Channel = input.Channel,
            StartBeat = start,
            DurationBeats = input.DefaultDurationBeats,
            MeasureIndex = Current.Index,
            LayerIndex = Current.LayerIndex,
        };
        track.Notes.Add(note);

        if (!input.IsOneShot)
            _open[(input.InstrumentId, input.MidiPitch)] = note;

        return note;
    }

    public void EndNote(string instrumentId, int pitch, double beatInMeasure)
    {
        if (!_open.Remove((instrumentId, pitch), out var note))
            return;

        double end = Math.Clamp(beatInMeasure, note.StartBeat, Score.BeatsPerMeasure);
        note.DurationBeats = Math.Max(1.0 / DivisionsPerBeat, end - note.StartBeat);
    }

    /// <summary>這個音符是否仍是已按下、尚未放開的音（鼓等一次性音不會進來）。</summary>
    public bool IsHeld(NoteEvent note) => _open.ContainsValue(note);

    /// <summary>
    /// 把目前小節封存，直到（不含）指定小節。仍按住的旋律音會在新小節開頭重新起音。
    /// </summary>
    public List<Measure> SealUntil(int exclusiveMeasureIndex, IReadOnlyList<HeldNote> stillHeld)
    {
        var sealedMeasures = new List<Measure>();
        while (Current.Index < exclusiveMeasureIndex)
        {
            foreach (var note in _open.Values)
                note.DurationBeats = Math.Max(1.0 / DivisionsPerBeat, Score.BeatsPerMeasure - note.StartBeat);

            _open.Clear();
            sealedMeasures.Add(Current);
            Score.Measures.Add(Current);

            Current = CreateMeasure(Current.Index + 1);
            foreach (var held in stillHeld)
            {
                if (!held.IsOneShot)
                    BeginNote(held, 0);
            }
        }

        return sealedMeasures;
    }

    private Measure CreateMeasure(int index) => new()
    {
        Index = index,
        BeatsPerMeasure = Score.BeatsPerMeasure,
        LayerIndex = index,
    };
}

/// <summary>樂理運算模型的入口。畫面層與未來時代都只呼叫這裡，不自己發明座標。</summary>
public static class MusicTheoryCore
{
    public const int MiddleC = 60;

    private static readonly string[] PitchClassNames = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
    private static readonly int[] PitchClassSteps = [0, 0, 1, 1, 2, 3, 3, 4, 4, 5, 5, 6];

    public static double QuantizeBeat(double beat, int divisionsPerBeat)
    {
        if (divisionsPerBeat <= 0)
            return beat;

        double step = 1.0 / divisionsPerBeat;
        return Math.Round(beat / step, MidpointRounding.AwayFromZero) * step;
    }

    public static string SpellPitch(int midiPitch)
    {
        int pc = ((midiPitch % 12) + 12) % 12;
        int octave = midiPitch / 12 - 1;
        return PitchClassNames[pc] + octave.ToString();
    }

    public static bool IsAccidental(int midiPitch)
    {
        int pc = ((midiPitch % 12) + 12) % 12;
        return pc is 1 or 3 or 6 or 8 or 10;
    }

    /// <summary>MIDI 音高對應到五線譜的級進位置（C=0, D=1...，含八度）。</summary>
    public static int DiatonicStep(int midiPitch)
    {
        int pc = ((midiPitch % 12) + 12) % 12;
        int octave = midiPitch >= 0 ? midiPitch / 12 : (midiPitch - 11) / 12;
        return octave * 7 + PitchClassSteps[pc];
    }

    public static float PitchInOctaves(int midiPitch) => (midiPitch - MiddleC) / 12f;

    public static TheoryVector3 MapNote(NoteEvent note, int beatsPerMeasure, float eraDepth = EraDepth.Past)
    {
        float bars = Math.Max(1, beatsPerMeasure);
        float x = note.MeasureIndex + (float)(note.StartBeat / bars);
        float y = PitchInOctaves(note.MidiPitch);
        float z = eraDepth + note.LayerIndex;
        return new TheoryVector3(x, y, z);
    }

    public static List<TheoryVector3> MapScore(Score score, float eraDepth = EraDepth.Past)
    {
        var points = new List<TheoryVector3>();
        foreach (var measure in score.Measures)
        {
            foreach (var note in measure.AllNotes)
                points.Add(MapNote(note, score.BeatsPerMeasure, eraDepth));
        }

        return points;
    }
}

/// <summary>新 3D 樂理空間的 X 軸表示方式。頻率模式以相對 C4 的 Hz 差為 X；線性音高模式以半音差為 X；大調／小調模式以音階級距為 X。</summary>
public enum HarmonicXAxisMode
{
    FrequencyOffsetHz,
    LinearPitchPosition,
    MajorScale,
    MinorScale,
}

/// <summary>
/// 純 C# 的 3D 樂理座標。X／Y／Z 的單位與 HarmonicCoordinateCalculator 一致。
/// 與舊的 TheoryVector3（時間、八度、層深）是兩套不同語意，不要混用。
/// 使用 double 保留頻率運算精度；畫面層再自行轉成 Godot.Vector3。
/// </summary>
public readonly record struct HarmonicCoordinate(double X, double Y, double Z)
{
    public override string ToString() =>
        FormattableString.Invariant($"({X:0.###}, {Y:0.###}, {Z:0.###})");
}

/// <summary>
/// 三維樂理空間的純數學計算器。以 C4（MIDI 60）為原點，實作：
/// X = 頻率偏移（Hz）或線性音高位置；Y = 相對 C4 的半音差；Z = 相對 C4 的有號純五度步數。
/// 同時提供國際音名（如 C4、F#4、G4）與頻率（Hz，如 440）的雙向解析。
/// </summary>
public static class HarmonicCoordinateCalculator
{
    public const int ReferenceMidi = 60;           // C4
    public const double ReferenceA4Hz = 440.0;      // A4 = MIDI 69

    private static readonly string[] SharpNames = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
    private static readonly string[] FlatNames = ["C", "D♭", "D", "E♭", "E", "F", "G♭", "G", "A♭", "A", "B♭", "B"];
    private static readonly int[] NaturalSemitoneOffsets = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] MajorScaleOffsets = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] MinorScaleOffsets = [0, 2, 3, 5, 7, 8, 10];

    /// <summary>C4 的精確頻率（十二平均律），約 261.625565 Hz。</summary>
    public static double ReferenceFrequencyHz => MidiToFrequency(ReferenceMidi);

    public static double MidiToFrequency(double midiNote) =>
        ReferenceA4Hz * Math.Pow(2.0, (midiNote - 69.0) / 12.0);

    public static double FrequencyToMidi(double frequencyHz)
    {
        ValidateFrequency(frequencyHz);
        return 69.0 + 12.0 * Math.Log2(frequencyHz / ReferenceA4Hz);
    }

    public static int FrequencyToNearestMidi(double frequencyHz)
    {
        double midi = FrequencyToMidi(frequencyHz);
        return (int)Math.Round(midi, MidpointRounding.AwayFromZero);
    }

    public static double FrequencyToSemitoneOffset(double frequencyHz)
    {
        return 12.0 * Math.Log2(frequencyHz / ReferenceFrequencyHz);
    }

    public static HarmonicCoordinate FromMidi(
        int midiPitch,
        HarmonicXAxisMode xAxis = HarmonicXAxisMode.FrequencyOffsetHz,
        int tonicMidi = ReferenceMidi)
    {
        if (midiPitch is < 0 or > 127)
            throw new ArgumentOutOfRangeException(nameof(midiPitch), "MIDI 音高必須在 0..127。");

        double frequencyHz = MidiToFrequency(midiPitch);
        double x = xAxis switch
        {
            HarmonicXAxisMode.FrequencyOffsetHz => frequencyHz - ReferenceFrequencyHz,
            HarmonicXAxisMode.LinearPitchPosition => midiPitch - ReferenceMidi,
            HarmonicXAxisMode.MajorScale => MajorScalePosition(midiPitch, tonicMidi),
            HarmonicXAxisMode.MinorScale => MinorScalePosition(midiPitch, tonicMidi),
            _ => midiPitch - ReferenceMidi,
        };
        double y = midiPitch - ReferenceMidi;
        double z = SignedFifthSteps(midiPitch - ReferenceMidi);
        return new HarmonicCoordinate(x, y, z);
    }

    /// <summary>
    /// 任意正頻率的座標。X、Y 保持連續；Z 使用最接近的十二平均律半音，
    /// 因為「±純五度步數」是離散值。例如 440 Hz 精確得到 A4 的 Y=9、Z=3。
    /// </summary>
    public static HarmonicCoordinate FromFrequency(
        double frequencyHz,
        HarmonicXAxisMode xAxis = HarmonicXAxisMode.FrequencyOffsetHz,
        int tonicMidi = ReferenceMidi)
    {
        ValidateFrequency(frequencyHz);

        double midiContinuous = FrequencyToMidi(frequencyHz);
        int nearestMidi = FrequencyToNearestMidi(frequencyHz);
        double x = xAxis switch
        {
            HarmonicXAxisMode.FrequencyOffsetHz => frequencyHz - ReferenceFrequencyHz,
            HarmonicXAxisMode.LinearPitchPosition => midiContinuous - ReferenceMidi,
            HarmonicXAxisMode.MajorScale => MajorScalePosition(nearestMidi, tonicMidi),
            HarmonicXAxisMode.MinorScale => MinorScalePosition(nearestMidi, tonicMidi),
            _ => midiContinuous - ReferenceMidi,
        };
        double y = midiContinuous - ReferenceMidi;
        double z = SignedFifthSteps(nearestMidi - ReferenceMidi);
        return new HarmonicCoordinate(x, y, z);
    }

    public static HarmonicCoordinate FromNoteName(
        string noteName,
        HarmonicXAxisMode xAxis = HarmonicXAxisMode.FrequencyOffsetHz,
        int tonicMidi = ReferenceMidi)
    {
        if (!TryParseNoteName(noteName, out int midiPitch))
            throw new FormatException($"無法解析音名：'{noteName}'。");
        return FromMidi(midiPitch, xAxis, tonicMidi);
    }

    /// <summary>
    /// 大調音階（Major，全全半全全全半 2-2-1-2-2-2-1）的線性位置。
    /// 七個自然音佔整數級 0..6；大調音階內其餘變化半音落在 .5。
    /// 例如主音 C：C=0、C#=0.5、D=1、E=2、F=3、F#=3.5、G=4、A=5、B=6、C'=7。
    /// </summary>
    public static double MajorScalePosition(int midiPitch, int tonicMidi = ReferenceMidi)
    {
        return ScalePosition(midiPitch, tonicMidi, MajorScaleOffsets);
    }

    /// <summary>
    /// 自然小調（Minor，全半全全半全全 2-1-2-2-1-2-2）的線性位置。
    /// 七個自然音佔整數級 0..6；其餘變化半音落在 .5。
    /// 例如 A 小調：A=0、A#=0.5、B=1、C=2、C#=2.5、D=3、D#=3.5、E=4、F=5、F#=5.5、G=6。
    /// </summary>
    public static double MinorScalePosition(int midiPitch, int tonicMidi = ReferenceMidi)
    {
        return ScalePosition(midiPitch, tonicMidi, MinorScaleOffsets);
    }

    private static double ScalePosition(int midiPitch, int tonicMidi, int[] scaleOffsets)
    {
        int semitoneOffset = midiPitch - tonicMidi;
        int octave = semitoneOffset >= 0
            ? semitoneOffset / 12
            : (semitoneOffset - 11) / 12;
        int pitchClass = ((semitoneOffset % 12) + 12) % 12;
        int degree = Array.IndexOf(scaleOffsets, pitchClass);
        if (degree >= 0)
            return octave * 7.0 + degree;

        for (int i = 0; i < scaleOffsets.Length; i++)
        {
            int low = scaleOffsets[i];
            int high = i + 1 < scaleOffsets.Length ? scaleOffsets[i + 1] : scaleOffsets[0] + 12;
            if (pitchClass > low && pitchClass < high)
                return octave * 7.0 + i + 0.5;
        }
        return octave * 7.0;
    }

    /// <summary>把 MIDI 音高轉成國際音名；MIDI 60 → C4。preferFlats 可選降記號拼寫（D♭、E♭、G♭、A♭、B♭）。</summary>
    public static string MidiToNoteName(int midiPitch, bool preferFlats = false)
    {
        int pitchClass = ((midiPitch % 12) + 12) % 12;
        int octave = (int)Math.Floor(midiPitch / 12.0) - 1;
        string[] names = preferFlats ? FlatNames : SharpNames;
        return names[pitchClass] + octave.ToString(CultureInfo.InvariantCulture);
    }

    public static double NoteNameToFrequency(string noteName)
    {
        if (!TryParseNoteName(noteName, out int midiPitch))
            throw new FormatException($"無法解析音名：'{noteName}'。");
        return MidiToFrequency(midiPitch);
    }

    /// <summary>頻率→最接近的國際音名；例如 440 Hz → A4。</summary>
    public static string FrequencyToNoteName(double frequencyHz)
    {
        int midiPitch = FrequencyToNearestMidi(frequencyHz);
        if (midiPitch is < 0 or > 127)
            throw new ArgumentOutOfRangeException(nameof(frequencyHz), "頻率超出標準 MIDI 音名範圍。");
        return MidiToNoteName(midiPitch);
    }

    public static bool TryParseNoteName(string? text, out int midiPitch)
    {
        midiPitch = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string s = text.Trim();
        if (s.Length < 2)
            return false;

        char letter = char.ToUpperInvariant(s[0]);
        int naturalIndex = letter switch
        {
            'C' => 0,
            'D' => 1,
            'E' => 2,
            'F' => 3,
            'G' => 4,
            'A' => 5,
            'B' => 6,
            _ => -1,
        };
        if (naturalIndex < 0)
            return false;

        int accidentalOffset = 0;
        int i = 1;
        while (i < s.Length)
        {
            char c = s[i];
            if (c is '#' or '♯')
            {
                accidentalOffset++;
                i++;
                continue;
            }
            if (c is 'b' or '♭')
            {
                accidentalOffset--;
                i++;
                continue;
            }
            break;
        }

        if (i >= s.Length)
            return false;
        if (!int.TryParse(
            s.AsSpan(i),
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out int octave))
            return false;

        midiPitch = (octave + 1) * 12 + NaturalSemitoneOffsets[naturalIndex] + accidentalOffset;
        return midiPitch is >= 0 and <= 127;
    }

    public static bool TryParseFrequency(string? text, out double frequencyHz)
    {
        frequencyHz = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string s = text.Trim();
        if (s.EndsWith("Hz", StringComparison.OrdinalIgnoreCase))
            s = s[..^2].TrimEnd();

        return double.TryParse(
            s,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out frequencyHz)
            && double.IsFinite(frequencyHz)
            && frequencyHz > 0;
    }

    /// <summary>手動輸入通用解析：先當音名，失敗再當頻率。例如 "C4"、"F#4"、"440"、"392Hz"。</summary>
    public static bool TryParsePitch(string? text, out double frequencyHz)
    {
        if (TryParseNoteName(text, out int midiPitch))
        {
            frequencyHz = MidiToFrequency(midiPitch);
            return true;
        }
        return TryParseFrequency(text, out frequencyHz);
    }

    private static int SignedFifthSteps(int semitoneOffset)
    {
        int pitchClass = ((semitoneOffset % 12) + 12) % 12;
        int fifthSteps = pitchClass * 7 % 12;
        if (fifthSteps > 6)
            fifthSteps -= 12;
        return fifthSteps;
    }

    private static void ValidateFrequency(double frequencyHz)
    {
        if (!double.IsFinite(frequencyHz) || frequencyHz <= 0)
            throw new ArgumentOutOfRangeException(nameof(frequencyHz), "頻率必須是大於 0 的有限數值。");
    }
}
/// <summary>分析器輸入：MIDI 音高與畫面世界座標（純資料，不依賴 Godot）。</summary>
public readonly record struct HarmonicAnalysisPoint(
    int MidiPitch,
    double X,
    double Y,
    double Z);

public sealed record HarmonicIntervalInfo(
    int Semitones,
    string Name,
    string ShortName,
    string Ratio,
    double Distance3D,
    double DissonanceWeight);

public sealed record HarmonicKeyFit(
    string Name,
    int Percentage,
    int TonicPitchClass,
    bool IsMajor);

public sealed class HarmonicAnalysisResult
{
    public required IReadOnlyList<HarmonicIntervalInfo> Intervals { get; init; }
    public required string IntervalSummary { get; init; }
    public required string ChordName { get; init; }
    public required int ChordRootPitchClass { get; init; }
    public required IReadOnlyList<HarmonicKeyFit> KeyFits { get; init; }
    public required int TensionScore { get; init; }
    public required string TensionStatus { get; init; }
    public required int FifthSpreadPercent { get; init; }
    public required int DissonancePercent { get; init; }
}

/// <summary>3D 樂理計算機的純 C# 和聲分析：音程、和弦、調性歸屬與張力分數。</summary>
public static class HarmonicAnalyzer
{
    private static readonly string[] IntervalNames =
    [
        "同度 P1", "小二度 m2", "大二度 M2", "小三度 m3", "大三度 M3",
        "純四度 P4", "增四度／三全音 TT", "純五度 P5", "小六度 m6", "大六度 M6",
        "小七度 m7", "大七度 M7",
    ];
    private static readonly string[] IntervalShorts =
        ["P1", "m2", "M2", "m3", "M3", "P4", "TT", "P5", "m6", "M6", "m7", "M7"];
    private static readonly int[] RatioNumerators = [1, 16, 9, 6, 5, 4, 45, 3, 8, 5, 9, 15];
    private static readonly int[] RatioDenominators = [1, 15, 8, 5, 4, 3, 32, 2, 5, 3, 5, 8];
    private static readonly double[] DissonanceWeights =
        [0.00, 0.95, 0.50, 0.20, 0.14, 0.07, 0.88];
    private static readonly int[] MajorOffsets = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] MinorOffsets = [0, 2, 3, 5, 7, 8, 10];

    private readonly record struct ChordTemplate(
        string Suffix,
        int[] Intervals,
        bool MajorWord = false,
        bool Dominant7 = false);

    private static readonly ChordTemplate[] ChordTemplates =
    [
        new("", [0, 4, 7], MajorWord: true),
        new("m", [0, 3, 7]),
        new("dim", [0, 3, 6]),
        new("aug", [0, 4, 8]),
        new("sus2", [0, 2, 7]),
        new("sus4", [0, 5, 7]),
        new("maj7", [0, 4, 7, 11]),
        new("7", [0, 4, 7, 10], Dominant7: true),
        new("m7", [0, 3, 7, 10]),
        new("m7b5", [0, 3, 6, 10]),
        new("dim7", [0, 3, 6, 9]),
        new("6", [0, 4, 7, 9]),
        new("m6", [0, 3, 7, 9]),
        new("mMaj7", [0, 3, 7, 11]),
    ];

    private readonly record struct KeyCandidate(int TonicPitchClass, bool IsMajor, int Percentage);

    public static HarmonicAnalysisResult Analyze(
        IReadOnlyList<HarmonicAnalysisPoint> inputPoints,
        bool preferFlats = false)
    {
        if (inputPoints.Count < 2)
        {
            return new HarmonicAnalysisResult
            {
                Intervals = [],
                IntervalSummary = "—",
                ChordName = "—",
                ChordRootPitchClass = -1,
                KeyFits = [],
                TensionScore = 0,
                TensionStatus = "等待選取",
                FifthSpreadPercent = 0,
                DissonancePercent = 0,
            };
        }

        var points = new List<HarmonicAnalysisPoint>(inputPoints);
        points.Sort((a, b) => a.MidiPitch.CompareTo(b.MidiPitch));

        var intervals = new List<HarmonicIntervalInfo>();
        for (int i = 1; i < points.Count; i++)
        {
            int semitones = points[i].MidiPitch - points[i - 1].MidiPitch;
            double dx = points[i].X - points[i - 1].X;
            double dy = points[i].Y - points[i - 1].Y;
            double dz = points[i].Z - points[i - 1].Z;
            double distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            intervals.Add(MakeInterval(semitones, distance));
        }
        var summary = new List<string>(intervals.Count);
        foreach (HarmonicIntervalInfo interval in intervals)
            summary.Add(interval.ShortName);

        var distinctPitchClasses = new SortedSet<int>();
        foreach (HarmonicAnalysisPoint point in points)
            distinctPitchClasses.Add(PitchClass(point.MidiPitch));
        int bassPitchClass = PitchClass(points[0].MidiPitch);

        ChordTemplate? chordTemplate = null;
        int chordRootPitchClass = bassPitchClass;
        bool chordFound = false;
        if (distinctPitchClasses.Count >= 3)
        {
            var rootOrder = new List<int> { bassPitchClass };
            for (int pitchClass = 0; pitchClass < 12; pitchClass++)
            {
                if (pitchClass != bassPitchClass)
                    rootOrder.Add(pitchClass);
            }
            foreach (int root in rootOrder)
            {
                foreach (ChordTemplate template in ChordTemplates)
                {
                    if (!MatchesChord(distinctPitchClasses, root, template))
                        continue;
                    chordRootPitchClass = root;
                    chordTemplate = template;
                    chordFound = true;
                    break;
                }
                if (chordFound)
                    break;
            }
        }

        string chordName;
        if (chordFound && chordTemplate.HasValue)
        {
            string rootName = PitchClassName(chordRootPitchClass, preferFlats);
            chordName = chordTemplate.Value.MajorWord
                ? $"{rootName} Major"
                : $"{rootName}{chordTemplate.Value.Suffix}";
        }
        else if (distinctPitchClasses.Count == 2)
        {
            int upperPitchClass = -1;
            foreach (int pitchClass in distinctPitchClasses)
            {
                if (pitchClass != bassPitchClass)
                    upperPitchClass = pitchClass;
            }
            int pcInterval = (upperPitchClass - bassPitchClass + 12) % 12;
            chordName = pcInterval == 7
                ? $"{PitchClassName(bassPitchClass, preferFlats)}5（強力和弦）"
                : $"二音動機（{IntervalShorts[pcInterval]}）";
        }
        else
        {
            chordName = "未識別和弦";
        }

        bool isDominant7 = chordTemplate?.Dominant7 ?? false;
        var keyCandidates = new List<KeyCandidate>(24);
        for (int tonic = 0; tonic < 12; tonic++)
        {
            for (int modeIndex = 0; modeIndex < 2; modeIndex++)
            {
                bool isMajor = modeIndex == 0;
                int[] scale = isMajor ? MajorOffsets : MinorOffsets;
                int inScale = 0;
                foreach (int pitchClass in distinctPitchClasses)
                {
                    if (Array.IndexOf(scale, PitchClass(pitchClass - tonic)) >= 0)
                        inScale++;
                }
                double coverage = inScale / (double)distinctPitchClasses.Count;
                double bonus = 0.0;
                if (tonic == chordRootPitchClass)
                    bonus = 30.0;
                else if (isDominant7 && PitchClass(chordRootPitchClass + 5) == tonic)
                    bonus = 25.0;
                else if (distinctPitchClasses.Contains(tonic))
                    bonus = 15.0;
                int percentage = Math.Clamp(
                    (int)Math.Round(coverage * 70.0 + bonus, MidpointRounding.AwayFromZero), 0, 100);
                keyCandidates.Add(new KeyCandidate(tonic, isMajor, percentage));
            }
        }
        keyCandidates.Sort((a, b) =>
        {
            int byScore = b.Percentage.CompareTo(a.Percentage);
            if (byScore != 0)
                return byScore;
            if (a.IsMajor != b.IsMajor)
                return a.IsMajor ? -1 : 1;
            return a.TonicPitchClass.CompareTo(b.TonicPitchClass);
        });

        var keyFits = new List<HarmonicKeyFit>(2);
        int keyCount = Math.Min(2, keyCandidates.Count);
        for (int i = 0; i < keyCount; i++)
        {
            KeyCandidate candidate = keyCandidates[i];
            string name = $"{PitchClassName(candidate.TonicPitchClass, preferFlats)} {(candidate.IsMajor ? "大調" : "小調")}";
            keyFits.Add(new HarmonicKeyFit(name, candidate.Percentage, candidate.TonicPitchClass, candidate.IsMajor));
        }

        double weightSum = 0.0;
        int pairCount = 0;
        for (int i = 0; i < points.Count; i++)
        {
            for (int j = i + 1; j < points.Count; j++)
            {
                int difference = PitchClass(points[j].MidiPitch - points[i].MidiPitch);
                int intervalClass = Math.Min(difference, 12 - difference);
                weightSum += DissonanceWeights[intervalClass];
                pairCount++;
            }
        }
        double dissonance = pairCount > 0 ? weightSum / pairCount : 0.0;

        double fifthSum = 0.0;
        foreach (HarmonicAnalysisPoint point in points)
        {
            int relativePitchClass = PitchClass(point.MidiPitch - chordRootPitchClass);
            fifthSum += Math.Abs(FifthStepsFromPitchClass(relativePitchClass));
        }
        double fifthSpread = Math.Clamp(fifthSum / (Math.Max(1, points.Count) * 6.0), 0.0, 1.0);
        int tensionScore = Math.Clamp(
            (int)Math.Round((0.55 * dissonance + 0.45 * fifthSpread) * 100.0, MidpointRounding.AwayFromZero),
            0, 100);
        string tensionStatus = tensionScore < 30
            ? "協和穩定"
            : tensionScore < 60 ? "中度色彩" : "高度緊張待解決";

        return new HarmonicAnalysisResult
        {
            Intervals = intervals,
            IntervalSummary = string.Join(" + ", summary),
            ChordName = chordName,
            ChordRootPitchClass = chordRootPitchClass,
            KeyFits = keyFits,
            TensionScore = tensionScore,
            TensionStatus = tensionStatus,
            FifthSpreadPercent = (int)Math.Round(fifthSpread * 100.0, MidpointRounding.AwayFromZero),
            DissonancePercent = (int)Math.Round(dissonance * 100.0, MidpointRounding.AwayFromZero),
        };
    }

    private static HarmonicIntervalInfo MakeInterval(int semitones, double distance)
    {
        if (semitones > 0 && semitones % 12 == 0)
        {
            int octaves = semitones / 12;
            string name = octaves == 1 ? "純八度 P8" : $"{octaves} 個八度";
            string shortName = octaves == 1 ? "P8" : $"8×{octaves}";
            int numerator = 1 << Math.Min(octaves, 20);
            return new HarmonicIntervalInfo(
                semitones, name, shortName, $"{numerator}:1", distance, 0.0);
        }

        int baseClass = semitones % 12;
        int baseOctaves = semitones / 12;
        string intervalName = IntervalNames[baseClass];
        string shortInterval = IntervalShorts[baseClass];
        int num = RatioNumerators[baseClass] << Math.Min(baseOctaves, 16);
        int den = RatioDenominators[baseClass];
        int divisor = Gcd(num, den);
        string ratio = $"{num / divisor}:{den / divisor}";
        if (baseOctaves > 0)
        {
            intervalName += $" +{baseOctaves} 八度";
            shortInterval += $"+{baseOctaves}8";
        }
        int intervalClass = Math.Min(baseClass, 12 - baseClass);
        return new HarmonicIntervalInfo(
            semitones, intervalName, shortInterval, ratio, distance, DissonanceWeights[intervalClass]);
    }

    private static bool MatchesChord(
        SortedSet<int> pitchClasses,
        int root,
        ChordTemplate template)
    {
        if (pitchClasses.Count != template.Intervals.Length)
            return false;
        foreach (int interval in template.Intervals)
        {
            if (!pitchClasses.Contains(PitchClass(root + interval)))
                return false;
        }
        return true;
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0)
        {
            int remainder = a % b;
            a = b;
            b = remainder;
        }
        return Math.Max(1, Math.Abs(a));
    }

    private static int PitchClass(int value) => ((value % 12) + 12) % 12;

    private static string PitchClassName(int pitchClass, bool preferFlats)
    {
        string noteName = HarmonicCoordinateCalculator.MidiToNoteName(60 + PitchClass(pitchClass), preferFlats);
        return noteName[..^1];
    }

    private static int FifthStepsFromPitchClass(int pitchClass)
    {
        int steps = PitchClass(pitchClass) * 7 % 12;
        if (steps > 6)
            steps -= 12;
        return steps;
    }
}
