using Godot;

namespace HarmonicVector.EraPast;

/// <summary>
/// 節拍器的發聲端。Core 的 MetronomeClock 只輸出拍點；
/// 這裡把拍點變成短促的合成滴答聲，因此可以完全關閉聲音而保留時鐘。
/// 重拍較高、一般拍較低。沒有任何外部音訊檔依賴。
/// </summary>
public partial class MetronomeClickPlayer : Node
{
    private AudioStreamPlayer _accent = null!;
    private AudioStreamPlayer _beat = null!;

    public override void _Ready()
    {
        _accent = new AudioStreamPlayer
        {
            Name = "Accent",
            Stream = CreateClick(1320.0, 0.075),
            VolumeDb = -9.0f,
        };
        _beat = new AudioStreamPlayer
        {
            Name = "Beat",
            Stream = CreateClick(880.0, 0.055),
            VolumeDb = -11.0f,
        };
        AddChild(_accent);
        AddChild(_beat);
    }

    public void PlayTick(bool downbeat)
    {
        if (_accent == null || _beat == null)
            return;

        AudioStreamPlayer player = downbeat ? _accent : _beat;
        player.Play();
    }

    public void StopAll()
    {
        _accent?.Stop();
        _beat?.Stop();
    }

    private static AudioStreamWav CreateClick(double frequencyHz, double seconds)
    {
        const int sampleRate = 44100;
        int sampleCount = (int)(sampleRate * seconds);
        var data = new byte[sampleCount * 2];

        for (int i = 0; i < sampleCount; i++)
        {
            double time = i / (double)sampleRate;
            double attack = Math.Min(1.0, time / 0.002);
            double decay = Math.Exp(-time * 58.0);
            double tone = Math.Sin(Math.Tau * frequencyHz * time)
                          + 0.25 * Math.Sin(Math.Tau * frequencyHz * 2.01 * time);
            double sample = 0.55 * attack * decay * tone;
            short pcm = (short)Math.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue);
            data[i * 2] = (byte)(pcm & 0xFF);
            data[i * 2 + 1] = (byte)((pcm >> 8) & 0xFF);
        }

        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = sampleRate,
            Stereo = false,
            Data = data,
        };
    }
}
