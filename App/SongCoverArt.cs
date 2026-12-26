using Godot;
using HarmonicVector.Core;

namespace HarmonicVector.App;

/// <summary>
/// 選歌大廳右欄的動態封面。有 CoverPath 時載入圖片；沒有時依調號、BPM、accent
/// 用 CanvasItem 幾何繪製獨一無二的 ERA_PAST 封面。
/// </summary>
public partial class SongCoverArt : Control
{
    private SongDefinition? _song;
    private Color _accent = UiKit.Cyan;
    private Texture2D? _coverTexture;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        Resized += QueueRedraw;
    }

    public void Configure(SongDefinition song, Color accent)
    {
        _song = song;
        _accent = accent;
        _coverTexture = null;
        if (!string.IsNullOrWhiteSpace(song.CoverPath) && ResourceLoader.Exists(song.CoverPath))
            _coverTexture = GD.Load<Texture2D>(song.CoverPath);
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 size = Size;
        if (size.X <= 0 || size.Y <= 0 || _song == null)
            return;

        float w = size.X;
        float h = size.Y;
        float unit = Mathf.Min(w, h);
        Rect2 rect = new(Vector2.Zero, size);
        Color accent = _accent;
        Color violet = new(0.61f, 0.46f, 0.98f);
        DrawCoverBackground(rect, accent);

        if (_coverTexture != null)
        {
            DrawTextureRect(_coverTexture, new Rect2(1f, 1f, w - 2f, h - 2f), false);
            DrawFrame(rect, accent);
            return;
        }

        int key = _song.KeyFifths + 7;
        float tempoPhase = (_song.TempoBpm % 17) / 17f;
        float cx = w * (0.65f + (key - 7) * 0.008f);
        float cy = h * (0.41f + tempoPhase * 0.05f);
        float halo = unit * 0.37f;

        // 柔和的光暈與同心幾何軌道：像一張可被樂理參數驅動的唱片封面。
        DrawCircle(new Vector2(cx, cy), halo, new Color(accent.R, accent.G, accent.B, 0.055f));
        for (int i = 0; i < 5; i++)
        {
            float radius = unit * (0.140f + i * 0.060f);
            Color ringColor = i % 2 == 0 ? accent : violet;
            float start = -Mathf.Pi * (0.20f + i * 0.04f) + key * 0.035f;
            float sweep = Mathf.Pi * (1.05f + ((_song.TempoBpm / 16 + i) % 3) * 0.22f);
            DrawArc(
                new Vector2(cx, cy),
                radius,
                start,
                start + sweep,
                96,
                new Color(ringColor.R, ringColor.G, ringColor.B, 0.62f - i * 0.075f),
                2.8f - i * 0.30f,
                true);
        }
        DrawCircle(new Vector2(cx, cy), unit * 0.102f, new Color(accent.R, accent.G, accent.B, 0.25f));
        DrawArc(new Vector2(cx, cy), unit * 0.102f, 0, Mathf.Tau, 64, new Color(UiKit.Ink, 0.75f), 1.8f, true);
        DrawCircle(new Vector2(cx, cy), unit * 0.035f, new Color(UiKit.Ink, 0.92f));

        // 斜向燈束與下方五線資料圖：每首歌的 key／BPM 改變波形。
        for (int i = 0; i < 4; i++)
        {
            Color beam = i % 2 == 0 ? accent : violet;
            DrawLine(
                new Vector2(-10f, h * (0.10f + i * 0.09f + tempoPhase * 0.04f)),
                new Vector2(w * 0.58f, h * (0.23f + i * 0.11f + tempoPhase * 0.04f)),
                new Color(beam.R, beam.G, beam.B, 0.13f),
                1.2f,
                true);
        }

        float staffLeft = w * 0.075f;
        float staffRight = w * 0.84f;
        float staffTop = h * 0.64f;
        float staffGap = h * 0.035f;
        for (int i = 0; i < 5; i++)
        {
            DrawLine(
                new Vector2(staffLeft, staffTop + i * staffGap),
                new Vector2(staffRight, staffTop + i * staffGap),
                new Color(UiKit.Ink, 0.14f),
                1.0f,
                true);
        }

        int noteCount = 6 + Mathf.Abs(_song.TempoBpm) % 3;
        float startX = w * 0.115f;
        float endX = w * 0.80f;
        float stepX = (endX - startX) / (noteCount - 1);
        var points = new Vector2[noteCount];
        for (int i = 0; i < noteCount; i++)
        {
            int offset = (key * 3 + i * 4 + _song.TempoBpm / 11) % 11 - 4;
            float y = staffTop + staffGap * 2.0f - offset * staffGap * 0.34f;
            points[i] = new Vector2(startX + i * stepX, y);
        }
        DrawPolyline(points, new Color(UiKit.Gold, 0.82f), 2.2f, true);
        for (int i = 0; i < noteCount; i++)
        {
            DrawCircle(points[i], i == noteCount - 1 ? 4.3f : 3.1f, new Color(UiKit.Ink, 0.95f));
            DrawArc(points[i], i == noteCount - 1 ? 7.2f : 5.4f, 0, Mathf.Tau, 24, new Color(accent, 0.82f), 1.5f, true);
        }

        Font font = ThemeDB.FallbackFont;
        DrawString(font, new Vector2(22f, 30f), "ERA_PAST  /  GEOMETRIC COVER", fontSize: 12, modulate: new Color(UiKit.Muted, 0.95f));
        string keyLabel = _song.AutoMatchKey
            ? "AUTO KEY"
            : KeySignature.FromMajorFifths(_song.KeyFifths).Name;
        Vector2 keySize = font.GetStringSize(keyLabel, HorizontalAlignment.Left, -1, 13);
        DrawString(font, new Vector2(w - keySize.X - 22f, 30f), keyLabel, fontSize: 13, modulate: new Color(accent, 0.98f));
        DrawString(font, new Vector2(22f, h - 20f), $"TEMPO {_song.TempoBpm:000} BPM", fontSize: 14, modulate: new Color(UiKit.Ink, 0.92f));

        DrawFrame(rect, accent);
    }

    private void DrawCoverBackground(Rect2 rect, Color accent)
    {
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.058f, 0.072f, 0.105f, 1f),
            BorderColor = new Color(accent, 0.45f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 12,
            CornerRadiusTopRight = 12,
            CornerRadiusBottomLeft = 12,
            CornerRadiusBottomRight = 12,
            AntiAliasing = true,
        };
        DrawStyleBox(style, rect);
    }

    private void DrawFrame(Rect2 rect, Color accent)
    {
        var frame = new StyleBoxFlat
        {
            BgColor = Colors.Transparent,
            BorderColor = new Color(accent, 0.62f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 12,
            CornerRadiusTopRight = 12,
            CornerRadiusBottomLeft = 12,
            CornerRadiusBottomRight = 12,
            AntiAliasing = true,
        };
        DrawStyleBox(frame, rect);
    }
}
