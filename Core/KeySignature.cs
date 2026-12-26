namespace HarmonicVector.Core;

/// <summary>一個音高在調號下的五線譜拼寫：字母、升降記號與八度。</summary>
public readonly record struct SpelledPitch(int LetterIndex, int Accidental, int Octave)
{
    private static readonly string[] LetterNames = ["C", "D", "E", "F", "G", "A", "B"];

    public int StaffStep => (Octave + 1) * 7 + LetterIndex;

    public string Name => LetterNames[LetterIndex] + KeySignature.AccidentalGlyph(Accidental) + Octave;
}

/// <summary>
/// 十五個常見大調的調號模型（Cb〜C#，Fifths = -7〜+7）。
/// Fifths 是在五度圈上的位置：C=0、G=+1、F=-1。
/// 同一個調號也適用於它的關係小調。
/// </summary>
public readonly record struct KeySignature
{
    private static readonly int[] NaturalPitchClasses = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] SharpOrderLetters = [3, 0, 4, 1, 5, 2, 6]; // F C G D A E B
    private static readonly int[] FlatOrderLetters = [6, 2, 5, 1, 4, 0, 3];    // B E A D G C F
    private static readonly string[] LetterNames = ["C", "D", "E", "F", "G", "A", "B"];
    private static readonly double[] MajorProfile =
        [6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88];

    public int Fifths { get; }

    private KeySignature(int fifths) => Fifths = fifths;

    /// <summary>從 C 開始，依五度圈排列的十五個調；供按鈕循環選擇。</summary>
    public static IReadOnlyList<int> AllMajorFifths { get; } =
        [0, 1, 2, 3, 4, 5, 6, 7, -1, -2, -3, -4, -5, -6, -7];

    public static KeySignature FromMajorFifths(int fifths)
    {
        if (fifths is < -7 or > 7)
            throw new ArgumentOutOfRangeException(nameof(fifths), "大調調號的五度圈位置必須在 -7 到 +7。");
        return new KeySignature(fifths);
    }

    public static string AccidentalGlyph(int accidental) => accidental switch
    {
        > 0 => "♯",
        < 0 => "♭",
        _ => "",
    };

    /// <summary>這個調號預設把某個字母升高(+1)、降低(-1)或保持自然(0)。</summary>
    public int AccidentalForLetter(int letterIndex)
    {
        if (Fifths > 0)
        {
            for (int i = 0; i < Fifths; i++)
                if (SharpOrderLetters[i] == letterIndex)
                    return 1;
        }
        else if (Fifths < 0)
        {
            for (int i = 0; i < -Fifths; i++)
                if (FlatOrderLetters[i] == letterIndex)
                    return -1;
        }
        return 0;
    }

    public string TonicName
    {
        get
        {
            int letter = Mod(Fifths * 4, 7);
            return LetterNames[letter] + AccidentalGlyph(AccidentalForLetter(letter));
        }
    }

    public string Name => $"{TonicName} 大調";

    public string AccidentalSummary
    {
        get
        {
            if (Fifths == 0)
                return "無升降號";

            string glyph = Fifths > 0 ? "♯" : "♭";
            int count = Math.Abs(Fifths);
            var letters = new string[count];
            for (int i = 0; i < count; i++)
            {
                int letter = Fifths > 0 ? SharpOrderLetters[i] : FlatOrderLetters[i];
                letters[i] = LetterNames[letter];
            }
            return $"{glyph} {string.Join(" ", letters)}";
        }
    }

    /// <summary>
    /// 把 MIDI 音高拼成這個調號下的音名。
    /// 黑鍵依調號方向選升或降；遇到取消調號升降時會回傳還原記號。
    /// </summary>
    public SpelledPitch Spell(int midiPitch)
    {
        int pitchClass = Mod(midiPitch, 12);
        int letterIndex = -1;
        int accidental = 0;

        // 1. 調號內的七個自然音級。
        for (int letter = 0; letter < 7; letter++)
        {
            int keyAccidental = AccidentalForLetter(letter);
            if (Mod(NaturalPitchClasses[letter] + keyAccidental, 12) == pitchClass)
            {
                letterIndex = letter;
                accidental = keyAccidental;
                break;
            }
        }

        // 2. 原本被調號改變的字母，用還原記號回到自然音。
        if (letterIndex < 0)
        {
            for (int letter = 0; letter < 7; letter++)
            {
                if (NaturalPitchClasses[letter] == pitchClass && AccidentalForLetter(letter) != 0)
                {
                    letterIndex = letter;
                    accidental = 0;
                    break;
                }
            }
        }

        // 3. 調號以外的變化音：升號的調用升號拼，降號的調用降號拼。
        if (letterIndex < 0)
        {
            for (int letter = 0; letter < 7; letter++)
            {
                if (Fifths >= 0 && Mod(NaturalPitchClasses[letter] + 1, 12) == pitchClass)
                {
                    letterIndex = letter;
                    accidental = 1;
                    break;
                }
                if (Fifths < 0 && Mod(NaturalPitchClasses[letter] - 1, 12) == pitchClass)
                {
                    letterIndex = letter;
                    accidental = -1;
                    break;
                }
            }
        }

        if (letterIndex < 0)
            throw new InvalidOperationException($"Cannot spell MIDI pitch {midiPitch} in {Name}.");

        // 八度以字母的自然音高為準。例如 B#3 與 C4 是相同 MIDI 音高。
        int naturalMidi = midiPitch - accidental;
        int octave = (int)Math.Floor(naturalMidi / 12.0) - 1;
        return new SpelledPitch(letterIndex, accidental, octave);
    }

    /// <summary>
    /// 以 Krumhansl-Schmuckler 大調音級輪廓做簡單的自動調號估計。
    /// 傳入的是已演奏的 MIDI 音高；沒有音符時回傳 C 大調。
    /// 這是 MVP 的啟發式，不是絕對的調性分析。
    /// </summary>
    public static KeySignature EstimateMajor(IEnumerable<int> midiPitches)
    {
        var histogram = new double[12];
        int count = 0;
        foreach (int pitch in midiPitches)
        {
            histogram[Mod(pitch, 12)] += 1.0;
            count++;
        }

        KeySignature best = FromMajorFifths(0);
        if (count == 0)
            return best;

        double bestScore = double.NegativeInfinity;
        foreach (int fifths in AllMajorFifths)
        {
            int tonic = Mod(fifths * 7, 12);
            double score = 0.0;
            for (int pitchClass = 0; pitchClass < 12; pitchClass++)
                score += histogram[pitchClass] * MajorProfile[Mod(pitchClass - tonic, 12)];

            bool betterScore = score > bestScore + 0.000001;
            bool tiedWithFewerAccidentals =
                Math.Abs(score - bestScore) <= 0.000001 && Math.Abs(fifths) < Math.Abs(best.Fifths);
            if (betterScore || tiedWithFewerAccidentals)
            {
                bestScore = score;
                best = FromMajorFifths(fifths);
            }
        }

        return best;
    }

    private static int Mod(int value, int modulus) => ((value % modulus) + modulus) % modulus;
}
