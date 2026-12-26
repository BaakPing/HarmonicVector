using Godot;

namespace HarmonicVector.App;

/// <summary>Pro Studio Dark 的背景：午夜碳黑漸層、極淡網格、青藍光環與少量琥珀參考線。</summary>
public partial class MenuBackdrop : Control
{
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        Vector2 size = Size;
        if (size.X <= 0 || size.Y <= 0)
            return;

        Color top = new(0.082f, 0.090f, 0.118f);
        Color bottom = new(0.047f, 0.055f, 0.075f);
        int bands = 44;
        for (int i = 0; i < bands; i++)
        {
            float t = i / (float)(bands - 1);
            float y0 = Mathf.Floor(size.Y * i / bands);
            float y1 = Mathf.Ceil(size.Y * (i + 1) / bands);
            DrawRect(new Rect2(0, y0, size.X, y1 - y0), top.Lerp(bottom, t));
        }

        // 極淡的工程網格：只作空間感，不與前景文字競爭。
        float spacing = 58f;
        Color grid = new(UiKit.Cyan, 0.035f);
        for (float x = 28f; x < size.X; x += spacing)
            DrawLine(new Vector2(x, 0), new Vector2(x, size.Y), grid, 1f);
        for (float y = 24f; y < size.Y; y += spacing)
            DrawLine(new Vector2(0, y), new Vector2(size.X, y), grid, 1f);

        Vector2 halo = new(size.X * 0.80f, size.Y * 0.36f);
        DrawCircle(halo, 300f, new Color(UiKit.Cyan, 0.018f));
        for (int i = 0; i < 7; i++)
        {
            float radius = 108f + i * 54f;
            DrawArc(halo, radius, 0, Mathf.Tau, 128, new Color(UiKit.Cyan, 0.070f), 1.2f, true);
        }

        for (int i = 0; i < 4; i++)
        {
            Vector2 from = new(size.X * 0.56f, size.Y * 0.18f + i * 15f);
            Vector2 to = new(size.X * 0.97f, size.Y * 0.61f + i * 15f);
            DrawLine(from, to, new Color(UiKit.Gold, 0.055f), 1.2f, true);
        }

        DrawRect(new Rect2(68f, 80f, 2f, 44f), new Color(UiKit.Cyan, 0.9f));
    }
}
