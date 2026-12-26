using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Difficulty selection panel (Normal / Nightmare / Hell), used from the main menu and
/// from the pause menu. Shows unlock state, unlock condition and configured multipliers.
/// </summary>
public partial class DifficultyPanel : Control
{
    private static readonly Rect2 Win = new(40, 30, 560, 300);
    private const int CardW = 168, CardH = 212, CardGap = 14;
    private static readonly Vector2 CardsOrigin = new(56, 68);

    private readonly Rect2[] _cardRects = new Rect2[3];
    private int _hoverCard = -1;
    private bool _fromPause;
    private System.Action<string> _onChosen;
    private string _selected;
    private SaveData _unlockSource;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        for (int i = 0; i < 3; i++)
            _cardRects[i] = new Rect2(CardsOrigin.X + i * (CardW + CardGap), CardsOrigin.Y, CardW, CardH);
    }

    public void Open(string current, System.Action<string> onChosen, bool fromPause = false, SaveData unlockSource = null)
    {
        _selected = current;
        _onChosen = onChosen;
        _fromPause = fromPause;
        _unlockSource = unlockSource;
        _hoverCard = -1;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Unlock state is read from the supplied save (main menu = active slot save), falling back to the live save.</summary>
    private bool IsUnlocked(string id) => Difficulty.IsUnlocked(id, _unlockSource ?? Difficulty.Data);

    /// <summary>Dev/test hook: exposes the unlock state the panel is currently displaying.</summary>
    public bool DebugIsUnlocked(string id) => IsUnlocked(id);

    /// <summary>Dev/test hook: picks a difficulty the same way a card click does.</summary>
    public void DebugChoose(string id)
    {
        if (!Visible || string.IsNullOrEmpty(id) || !IsUnlocked(id)) return;
        var cb = _onChosen;
        _selected = id;
        Close();
        cb?.Invoke(id);
    }

    public void Close()
    {
        Visible = false;
        _onChosen = null;
        _unlockSource = null;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int hov = -1;
        var diffs = DataRegistry.Difficulties;
        for (int i = 0; i < diffs.Count && i < 3; i++)
            if (_cardRects[i].HasPoint(m)) hov = i;
        _hoverCard = hov;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Visible) return;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.72f));
        PanelKit.DrawWindow(this, Win, "难度选择");

        var diffs = DataRegistry.Difficulties;
        for (int i = 0; i < diffs.Count && i < 3; i++)
        {
            var d = diffs[i];
            var r = _cardRects[i];
            bool unlocked = IsUnlocked(d.Id);
            bool isCur = _selected == d.Id;
            bool hov = _hoverCard == i;
            Color accent = Color.FromHtml(string.IsNullOrEmpty(d.Color) ? "#d8d4c8" : d.Color);
            DrawRect(r, isCur ? new Color(accent.R * 0.25f, accent.G * 0.25f, accent.B * 0.25f, 0.95f) : (hov && unlocked ? new Color(0.12f, 0.1f, 0.2f, 0.92f) : new Color(0.06f, 0.05f, 0.11f, 0.9f)));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 2), new Color(accent.R, accent.G, accent.B, unlocked ? 0.95f : 0.35f));
            DrawRect(new Rect2(r.Position.X, r.End.Y - 1, r.Size.X, 1), new Color(0.2f, 0.18f, 0.3f, 0.8f));

            float cx = r.Position.X + r.Size.X / 2f;
            UiKit.DrawText(this, d.Name, cx, r.Position.Y + 8, unlocked ? accent : UiKit.Muted, 16, false, 1);
            string state = unlocked ? (isCur ? "当前难度" : "已解锁") : "未解锁";
            UiKit.DrawText(this, state, cx, r.Position.Y + 28, unlocked ? (isCur ? UiKit.Green : UiKit.TextCol) : UiKit.Red, 12, false, 1);

            float x = r.Position.X + 8;
            float y = r.Position.Y + 46;
            // description wrapped to card width
            var lines = UiKit.WrapText(d.Desc ?? "", r.Size.X - 16, 12);
            for (int k = 0; k < lines.Count && k < 3; k++)
            {
                UiKit.DrawText(this, lines[k], x, y, new Color(0.78f, 0.76f, 0.85f), 12);
                y += 12;
            }
            y += 4;
            UiKit.DrawText(this, "怪物倍率", x, y, UiKit.Gold, 12); y += 12;
            UiKit.DrawText(this, $"生命×{d.MonsterHp:0.##}  伤害×{d.MonsterDmg:0.##}", x, y, UiKit.TextCol, 12); y += 12;
            UiKit.DrawText(this, $"防御×{d.MonsterDefense:0.##}  经验×{d.MonsterXp:0.##}", x, y, UiKit.TextCol, 12); y += 12;
            UiKit.DrawText(this, $"全抗+{d.MonsterResist:0}%  Boss生命×{d.BossHp:0.##}", x, y, UiKit.TextCol, 12); y += 12;
            UiKit.DrawText(this, "掉落加成", x, y, UiKit.Gold, 12); y += 12;
            UiKit.DrawText(this, $"掉率×{d.DropChance:0.##}  MF+{d.MagicFindBonus:0}", x, y, UiKit.TextCol, 12); y += 12;
            UiKit.DrawText(this, $"稀有×{d.RareBonus:0.##}  独特×{d.UniqueBonus:0.##}", x, y, UiKit.TextCol, 12); y += 14;

            if (!unlocked)
            {
                var ul = UiKit.WrapText("解锁：" + (d.UnlockText ?? "未解锁"), r.Size.X - 16, 12);
                for (int k = 0; k < ul.Count && k < 3; k++)
                {
                    UiKit.DrawText(this, ul[k], x, y, UiKit.Red, 12);
                    y += 12;
                }
            }
            else if (hov && !isCur)
            {
                UiKit.DrawText(this, "点击选择", cx, r.End.Y - 18, Colors.White, 12, false, 1);
            }
        }

        UiKit.DrawText(this, "点击已解锁难度选择 · Esc 关闭", 320, Win.End.Y - 16, UiKit.Muted, 12, false, 1);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            if (PanelKit.CloseRect(Win).HasPoint(mb.Position)) { Close(); AcceptEvent(); return; }
            var diffs = DataRegistry.Difficulties;
            for (int i = 0; i < diffs.Count && i < 3; i++)
            {
                if (!_cardRects[i].HasPoint(mb.Position)) continue;
                var d = diffs[i];
                if (!IsUnlocked(d.Id))
                {
                    AudioManager.I?.PlaySfx("error", -8f);
                    AcceptEvent();
                    return;
                }
                AudioManager.I?.PlaySfx("ui_click", -8f, 0.03f);
                var cb = _onChosen;
                _selected = d.Id;
                Close();
                cb?.Invoke(d.Id);
                AcceptEvent();
                return;
            }
            AcceptEvent();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventKey k && k.Pressed && !k.Echo && (k.PhysicalKeycode == Key.Escape || k.Keycode == Key.Escape))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }
}
