namespace HarmonicVector.Core;

/// <summary>
/// 可以在「過去」演奏工作階段開啟的歌曲設定。
/// 目前是資料化的演奏預設，尚未附加歌曲音頻；未來的歌曲播放器可讀取同一份設定。
/// </summary>
public sealed record SongDefinition(
    string Id,
    string Title,
    string Tagline,
    int TempoBpm,
    int BeatsPerMeasure,
    int KeyFifths,
    bool AutoMatchKey,
    bool IsImprov = false,
    string Creator = "HV Studio · 原創預設",
    string Instruments = "電鋼琴／單聲部",
    string? CoverPath = null);

/// <summary>演奏預設清單。所有數值都是資料，選歌畫面與演奏時鐘共用；Creator／Instruments 只供清單卡片顯示。</summary>
public static class SongCatalog
{
    public static IReadOnlyList<SongDefinition> All { get; } =
    [
        new(
            "first-light",
            "晨光練習曲",
            "C 大調的白色起點。慢慢把一個小節，疊成一首歌。",
            84,
            4,
            0,
            false,
            Creator: "HV Studio · 晨間原創系列",
            Instruments: "電鋼琴／單聲部"),
        new(
            "night-waltz",
            "夜行圓舞曲",
            "三拍子的擺盪，G 大調。聽見一個升記號如何改變告別。",
            108,
            3,
            1,
            false,
            Creator: "HV Studio · 夜行原創系列",
            Instruments: "電鋼琴／三拍律動"),
        new(
            "open-canvas",
            "自由即興",
            "沒有預設答案。邊彈邊讓系統依你的音符自動匹配調號。",
            96,
            4,
            0,
            true,
            true,
            Creator: "HarmonicVector Community",
            Instruments: "電鋼琴／自由合奏"),
        new(
            "afternoon-breeze",
            "午後微風",
            "降 B 大調的從容呼吸，適合練習和弦與圓滑連奏。",
            92,
            4,
            -2,
            false,
            Creator: "HV Studio · 原創預設",
            Instruments: "電鋼琴／多軌和弦"),
        new(
            "stardust-etude",
            "星塵練習曲",
            "D 大調的明亮跳躍，用兩顆升記號寫下夜空的火花。",
            128,
            4,
            2,
            false,
            Creator: "HV Studio · 原創預設",
            Instruments: "電鋼琴／單聲部"),
        new(
            "rain-waltz",
            "雨後圓舞曲",
            "F 大調的三拍子，讓每一次落鍵像雨滴落在窗邊。",
            120,
            3,
            -1,
            false,
            Creator: "HV Studio · 原創預設",
            Instruments: "電鋼琴／多軌合奏"),
        new(
            "neon-five",
            "霓虹五拍",
            "A 大調的不對稱律動，五拍一小節的未來感脈搏。",
            144,
            5,
            3,
            false,
            Creator: "HV Studio · 原創預設",
            Instruments: "電鋼琴／多軌合奏"),
        new(
            "midnight-blue",
            "午夜藍調",
            "降 E 大調的深沉夜色，緩慢呼吸的長線條練習。",
            76,
            4,
            -3,
            false,
            Creator: "HV Studio · 原創預設",
            Instruments: "電鋼琴／單聲部"),
    ];
}
