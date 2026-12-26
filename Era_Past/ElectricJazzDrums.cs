using HarmonicVector.Core;

namespace HarmonicVector.EraPast;

/// <summary>電爵士鼓：節奏聲部。對應 General MIDI 第 10 軌（頻道 9），音符是短打擊。</summary>
public sealed class ElectricJazzDrums : ElectricInstrument
{
    public override string Id => "electric-jazz-drums";
    public override string DisplayName => "電爵士鼓";
    public override InstrumentRole Role => InstrumentRole.Rhythm;
    public override int PreferredMidiChannel => 9;
    public override bool IsOneShot => true;
    public override double DefaultDurationBeats => 0.25;

    public override bool HandlesChannel(int channel) => channel == 9;

    public override string DescribePitch(int midiPitch) => midiPitch switch
    {
        35 or 36 => "大鼓 Kick",
        38 or 40 => "軍鼓 Snare",
        42 => "閉合 Hi-Hat",
        46 => "開放 Hi-Hat",
        45 or 47 or 48 or 50 => "筒鼓 Tom",
        49 or 57 => "碎音鈸 Crash",
        51 => "騎鈸 Ride",
        _ => "打擊 " + midiPitch,
    };
}
