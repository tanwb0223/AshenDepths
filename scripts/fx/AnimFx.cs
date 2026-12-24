using Godot;

namespace AshenDepths;

/// <summary>Plays a horizontal sprite-sheet animation and frees itself when done.</summary>
public partial class AnimFx : Sprite2D
{
    public int Cols = 1;
    public int Frames = 1;
    public float Fps = 12f;
    public bool Loop;
    public float Delay;
    public float FadeOut = 0f;
    public float StartScale = 1f;
    public float EndScale = 1f;
    public Vector2 RotateVelocity;

    private float _time;
    private float _delayLeft;
    private float _cellW, _cellH;
    private int _lastFrame = -1;
    private float _fadeLeft;
    private float _totalLife;

    public override void _Ready()
    {
        RegionEnabled = true;
        Centered = true;
        _delayLeft = Delay;
        if (Texture != null)
        {
            _cellW = Texture.GetWidth() / (float)Cols;
            int rows = Mathf.Max(1, (Frames + Cols - 1) / Cols);
            _cellH = Texture.GetHeight() / (float)rows;
        }
        if (Delay > 0) Visible = false;
        UpdateRegionFrame(0);
        if (FadeOut > 0) _fadeLeft = FadeOut;
    }

    private void UpdateRegionFrame(int f)
    {
        if (f == _lastFrame || _cellW <= 0) return;
        _lastFrame = f;
        int col = f % Cols;
        int row = f / Cols;
        RegionRect = new Rect2(col * _cellW, row * _cellH, _cellW, _cellH);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_delayLeft > 0)
        {
            _delayLeft -= dt;
            if (_delayLeft > 0) return;
            Visible = true;
        }
        _time += dt;
        _totalLife += dt;
        if (FadeOut > 0f && _totalLife >= FadeOut)
        {
            QueueFree();
            return;
        }
        int f = (int)(_time * Fps);
        if (Loop)
        {
            f %= Frames;
        }
        else if (f >= Frames)
        {
            QueueFree();
            return;
        }
        UpdateRegionFrame(f);
        if (RotateVelocity != Vector2.Zero) Rotation += RotateVelocity.X * dt;
        if (EndScale != StartScale)
        {
            float t = FadeOut > 0 ? Mathf.Clamp(_totalLife / FadeOut, 0f, 1f) : Mathf.Clamp(f / (float)Frames, 0f, 1f);
            Scale = Vector2.One * Mathf.Lerp(StartScale, EndScale, t);
        }
        if (FadeOut > 0)
        {
            float a = 1f - _totalLife / FadeOut;
            Modulate = new Color(Modulate.R, Modulate.G, Modulate.B, Mathf.Clamp(a, 0f, 1f));
        }
    }
}
