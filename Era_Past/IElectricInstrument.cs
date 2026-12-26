using HarmonicVector.Core;

namespace HarmonicVector.EraPast;

/// <summary>
/// 所有「電___」樂器的統一介面。新增電吉他、合成器時，繼承 <see cref="ElectricInstrument"/>，
/// 給一個新的 Id，再向 <c>MidiInputReceiver.Register</c> 註冊即可，不必改樂譜資料結構。
/// </summary>
public interface IElectricInstrument
{
    string Id { get; }
    string DisplayName { get; }
    InstrumentRole Role { get; }

    /// <summary>GM 鼓組是第 10 軌，程式裡的頻道編號為 9。旋律樂器回傳 -1。</summary>
    int PreferredMidiChannel { get; }

    bool IsOneShot { get; }
    double DefaultDurationBeats { get; }

    bool HandlesChannel(int channel);
    string DescribePitch(int midiPitch);
    HeldNote ToHeld(int midiPitch, int velocity, int channel);
}

public abstract class ElectricInstrument : IElectricInstrument
{
    public abstract string Id { get; }
    public abstract string DisplayName { get; }
    public abstract InstrumentRole Role { get; }

    public virtual int PreferredMidiChannel => -1;
    public virtual bool IsOneShot => false;
    public virtual double DefaultDurationBeats => 0.5;

    public virtual bool HandlesChannel(int channel)
        => PreferredMidiChannel >= 0 && channel == PreferredMidiChannel;

    public abstract string DescribePitch(int midiPitch);

    public HeldNote ToHeld(int midiPitch, int velocity, int channel) => new()
    {
        InstrumentId = Id,
        DisplayName = DisplayName,
        Role = Role,
        IsOneShot = IsOneShot,
        DefaultDurationBeats = DefaultDurationBeats,
        MidiPitch = midiPitch,
        Velocity = velocity,
        Channel = channel,
    };
}
