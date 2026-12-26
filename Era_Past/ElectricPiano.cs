using HarmonicVector.Core;

namespace HarmonicVector.EraPast;

/// <summary>電鋼琴：旋律／和聲聲部。吃除了 GM 鼓軌以外的 MIDI 頻道。</summary>
public sealed class ElectricPiano : ElectricInstrument
{
    public override string Id => "electric-piano";
    public override string DisplayName => "電鋼琴";
    public override InstrumentRole Role => InstrumentRole.Melody;
    public override double DefaultDurationBeats => 0.5;

    public override bool HandlesChannel(int channel) => channel != 9;

    public override string DescribePitch(int midiPitch) => MusicTheoryCore.SpellPitch(midiPitch);
}
