using Godot;
using HarmonicVector.Core;

namespace HarmonicVector.EraPast;

/// <summary>
/// 接收實體 MIDI，並用電腦鍵盤模擬電鋼琴與電爵士鼓。
/// 字母鍵是旋律，數字鍵是節奏；兩者可以同時演奏。
/// </summary>
public partial class MidiInputReceiver : Node
{
    // OS.OpenMidiInputs() 是整個程式共用的設定。每開一次演奏場景都呼叫，
    // 會把同一部琴重複登錄成多個 MIDI 輸入，之後一個按鍵就收多次。
    private static bool _midiSystemOpened;

    private static readonly Dictionary<Key, int> PianoKeys = new()
    {
        { Key.A, 60 }, { Key.W, 61 }, { Key.S, 62 }, { Key.E, 63 },
        { Key.D, 64 }, { Key.F, 65 }, { Key.O, 66 }, { Key.G, 67 },
        { Key.Y, 68 }, { Key.H, 69 }, { Key.U, 70 }, { Key.J, 71 },
        { Key.K, 72 },
    };

    private static readonly Dictionary<Key, int> DrumKeys = new()
    {
        { Key.Key1, 36 },
        { Key.Key2, 38 },
        { Key.Key3, 42 },
        { Key.Key4, 46 },
        { Key.Key5, 45 },
        { Key.Key6, 49 },
    };

    private readonly List<IElectricInstrument> _instruments = [];
    private readonly Dictionary<Key, HeldNote> _heldKeys = [];
    private readonly Dictionary<(int Channel, int Pitch), HeldNote> _heldMidi = [];

    private int _pianoOctaveOffset;
    private bool _forceMidiToDrums;

    public bool ForceMidiToDrums => _forceMidiToDrums;
    public int PianoOctaveOffset => _pianoOctaveOffset;

    public event Action<HeldNote>? NoteStarted;
    public event Action<string, int>? NoteReleased;

    /// <summary>開啟整個程式的 MIDI 輸入（全域只需一次）；3D Plot 等附加工具也可直接呼叫。</summary>
    public static void EnsureMidiOpened()
    {
        if (_midiSystemOpened)
            return;

        // Godot 預設不會偵測 MIDI 裝置；沒有這一行，實體電鋼琴的 NoteOn 不會送進來。
        OS.OpenMidiInputs();
        _midiSystemOpened = true;
        GD.Print("MIDI devices: ", string.Join(", ", OS.GetConnectedMidiInputs()));
    }

    public override void _Ready()
    {
        EnsureMidiOpened();
        SetProcessUnhandledInput(true);
    }

    public void Register(IElectricInstrument instrument)
    {
        if (_instruments.Exists(existing => existing.Id == instrument.Id))
            return;

        _instruments.Add(instrument);
    }

    public IReadOnlyList<HeldNote> CaptureHeld()
    {
        var held = new List<HeldNote>(_heldKeys.Count + _heldMidi.Count);
        held.AddRange(_heldKeys.Values);
        held.AddRange(_heldMidi.Values);
        return held;
    }

    public IElectricInstrument? Resolve(int channel, bool forceDrums)
    {
        if (forceDrums)
            return _instruments.Find(instrument => instrument.Role == InstrumentRole.Rhythm);

        IElectricInstrument? fallback = null;
        IElectricInstrument? exact = null;
        foreach (var instrument in _instruments)
        {
            if (!instrument.HandlesChannel(channel))
                continue;

            fallback ??= instrument;
            if (instrument.PreferredMidiChannel == channel)
                exact = instrument;
        }

        return exact ?? fallback ?? _instruments.FirstOrDefault();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMidi midi:
                HandleMidi(midi);
                break;
            case InputEventKey key:
                HandleKey(key);
                break;
        }
    }

    private void HandleMidi(InputEventMidi midi)
    {
        bool noteOn = midi.Message == MidiMessage.NoteOn && midi.Velocity > 0;
        bool noteOff = midi.Message == MidiMessage.NoteOff || (midi.Message == MidiMessage.NoteOn && midi.Velocity == 0);
        if (!noteOn && !noteOff)
            return;

        var instrument = Resolve(midi.Channel, _forceMidiToDrums);
        if (instrument == null)
            return;

        var key = (midi.Channel, midi.Pitch);
        if (noteOn)
        {
            var held = instrument.ToHeld(midi.Pitch, midi.Velocity, midi.Channel);
            _heldMidi[key] = held;
            if (!instrument.IsOneShot)
                NoteStarted?.Invoke(held);
            else
            {
                NoteStarted?.Invoke(held);
                _heldMidi.Remove(key);
            }

            return;
        }

        if (_heldMidi.Remove(key, out var released))
            NoteReleased?.Invoke(released.InstrumentId, released.MidiPitch);
        else
            NoteReleased?.Invoke(instrument.Id, midi.Pitch);
    }

    private void HandleKey(InputEventKey key)
    {
        if (key.Echo)
            return;

        if (key.Pressed && key.Keycode == Key.Tab)
        {
            _forceMidiToDrums = !_forceMidiToDrums;
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Pressed && key.Keycode == Key.Z)
        {
            _pianoOctaveOffset = Math.Max(-3, _pianoOctaveOffset - 1);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Pressed && key.Keycode == Key.X)
        {
            _pianoOctaveOffset = Math.Min(3, _pianoOctaveOffset + 1);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (PianoKeys.TryGetValue(key.Keycode, out int pianoPitch))
        {
            HandleKeyboardVoice(key, pianoPitch + _pianoOctaveOffset * 12, InstrumentRole.Melody, channel: 0);
            return;
        }

        if (DrumKeys.TryGetValue(key.Keycode, out int drumPitch))
            HandleKeyboardVoice(key, drumPitch, InstrumentRole.Rhythm, channel: 9);
    }

    private void HandleKeyboardVoice(InputEventKey key, int pitch, InstrumentRole role, int channel)
    {
        var instrument = _instruments.Find(candidate => candidate.Role == role);
        if (instrument == null)
            return;

        if (key.Pressed)
        {
            if (_heldKeys.ContainsKey(key.Keycode))
                return;

            var held = instrument.ToHeld(pitch, velocity: 100, channel);
            _heldKeys[key.Keycode] = held;
            NoteStarted?.Invoke(held);
            if (instrument.IsOneShot)
                _heldKeys.Remove(key.Keycode);
        }
        else if (_heldKeys.Remove(key.Keycode, out var released))
        {
            NoteReleased?.Invoke(released.InstrumentId, released.MidiPitch);
        }

        GetViewport().SetInputAsHandled();
    }
}
