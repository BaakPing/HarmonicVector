using Godot;
using System;
using System.Collections.Generic;

namespace HarmonicVector.EraPast;

public partial class PianoSynthPlayer : Node
{
	private readonly List<AudioStreamPlayer> _voices = [];
	private readonly Dictionary<int, AudioStreamWav> _tones = [];
	private int _nextVoice;

	public override void _Ready()
	{
		for (int i = 0; i < 16; i++)
		{
			var voice = new AudioStreamPlayer
			{
				Name = $"Voice{i + 1}",
				VolumeDb = -8.0f,
			};
			AddChild(voice);
			_voices.Add(voice);
		}
	}
	 
	public void PlayNote(int midiPitch)
	{
		if (!_tones.TryGetValue(midiPitch, out AudioStreamWav? tone))
		{
			double hz = 440.0 * Math.Pow(2.0, (midiPitch - 69) / 12.0);
			tone = CreateTone(hz);
			_tones[midiPitch] = tone;
		}

		AudioStreamPlayer voice = _voices[_nextVoice];
		_nextVoice = (_nextVoice + 1) % _voices.Count;
		voice.Stream = tone;
		voice.Play();
	}

	private static AudioStreamWav CreateTone(double hz)
	{
		const int rate = 44100;
		int count = (int)(rate * 0.7);
		var data = new byte[count * 2];

		for (int i = 0; i < count; i++)
		{
			double t = i / (double)rate;
			double envelope = Math.Min(1.0, t / 0.008) * Math.Exp(-t * 6.0);
			double phase = Math.Tau * hz * t;
			double sample = (Math.Sin(phase) + 0.28 * Math.Sin(phase * 2.0)) * envelope * 0.5;
			short pcm = (short)Math.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue);
			data[i * 2] = (byte)(pcm & 0xFF);
			data[i * 2 + 1] = (byte)((pcm >> 8) & 0xFF);
		}

		return new AudioStreamWav
		{
			Format = AudioStreamWav.FormatEnum.Format16Bits,
			MixRate = rate,
			Stereo = false,
			Data = data,
		};
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	public override void _Process(double delta)
	{
	}
}
