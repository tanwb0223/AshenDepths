using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Title screen with animated embers and main buttons.</summary>
public partial class MainMenu : Control
{
    private Button _continue, _new, _quit;
    private float _t;

    private struct Ember { public Vector2 Pos; public float Speed; public float Phase; public float Size; public Color Color; }
    private readonly List<Ember> _embers = new();

    public void Build()
    {
        Size = new Vector2(640, 360);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;

        var rng = new Random(7);
        for (int i = 0; i < 46; i++)
        {
            var col = i % 3 == 0 ? new Color("#ffe066") : i % 3 == 1 ? new Color("#ff9a3c") : new Color("#ffb020");
            _embers.Add(new Ember
            {
                Pos = new Vector2(rng.Next(0, 640), rng.Next(0, 360)),
                Speed = 7f + (float)rng.NextDouble() * 18f,
                Phase = (float)rng.NextDouble() * 6.28f,
                Size = rng.NextDouble() < 0.3 ? 2f : 1f,
                Color = col,
            });
        }

        _continue = UiKit.MakeButton("继续旅程", () => Game.I.ContinueGame(), 120, 26);
        _continue.Position = new Vector2(260, 200);
        AddChild(_continue);

        _new = UiKit.MakeButton("新的旅程", () => Game.I.StartNewGame(), 120, 26);
        _new.Position = new Vector2(260, 234);
        AddChild(_new);

        _quit = UiKit.MakeButton("退出游戏", () => GetTree().Quit(), 120, 26);
        _quit.Position = new Vector2(260, 268);
        AddChild(_quit);
    }

    public void SetHasSave(bool v)
    {
        _continue.Visible = v;
        if (v)
        {
            _new.Position = new Vector2(260, 234);
            _quit.Position = new Vector2(260, 268);
        }
        else
        {
            _new.Position = new Vector2(260, 214);
            _quit.Position = new Vector2(260, 248);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        for (int i = 0; i < _embers.Count; i++)
        {
            var e = _embers[i];
            e.Pos.Y -= e.Speed * dt;
            e.Pos.X += Mathf.Sin(_t * 1.3f + e.Phase) * 10f * dt;
            if (e.Pos.Y < -4)
            {
                e.Pos.Y = 364;
                e.Pos.X = (e.Pos.X + 197) % 640;
            }
            _embers[i] = e;
        }
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        DrawTexture(UiKit.Tex("ui/title_bg.png"), Vector2.Zero);
        foreach (var e in _embers)
        {
            float a = 0.45f + 0.4f * Mathf.Sin(_t * 3f + e.Phase);
            DrawRect(new Rect2(Mathf.Round(e.Pos.X), Mathf.Round(e.Pos.Y), e.Size, e.Size), new Color(e.Color.R, e.Color.G, e.Color.B, a));
        }

        // title
        UiKit.DrawText(this, "灰烬深渊", 323, 63, new Color(0.02f, 0.01f, 0.04f, 0.9f), 48, false, 1);
        UiKit.DrawText(this, "灰烬深渊", 320, 60, new Color("#f2d16b"), 48, outline: true, align: 1);
        // decorative line
        DrawRect(new Rect2(220, 130, 200, 1), new Color(0.55f, 0.45f, 0.25f, 0.9f));
        DrawRect(new Rect2(260, 132, 120, 1), new Color(0.3f, 0.24f, 0.14f, 0.8f));
        UiKit.DrawText(this, "A S H E N   D E P T H S", 320, 138, new Color("#c8a860"), 12, outline: true, align: 1);

        UiKit.DrawText(this, "WASD/点击 移动 · 点击敌人攻击 · 1/2/3 技能 · Q 药水", 320, 322, new Color("#b0acc0"), 12, outline: true, align: 1);
        UiKit.DrawText(this, "I 背包 · C 角色 · K 技能 · Esc 菜单", 320, 338, new Color("#7a768c"), 12, outline: true, align: 1);
        UiKit.DrawText(this, "像素 ARPG · 全部美术与音频由 AI 生成", 320, 350, new Color("#56526a"), 12, align: 1);
    }
}

/// <summary>Death overlay with retry / menu buttons.</summary>
public partial class DeathScreen : Control
{
    public void Build()
    {
        Size = new Vector2(640, 360);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;

        var retry = UiKit.MakeButton("重新挑战本层", () => Game.I.RetryFloor(), 130, 26);
        retry.Position = new Vector2(255, 216);
        AddChild(retry);
        var menu = UiKit.MakeButton("返回主菜单", () => Game.I.BackToMenu(true), 130, 26);
        menu.Position = new Vector2(255, 250);
        AddChild(menu);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.04f, 0.01f, 0.02f, 0.8f));
        UiKit.DrawText(this, "你已倒下", 322, 98, new Color(0.02f, 0.0f, 0.01f, 0.9f), 36, false, 1);
        UiKit.DrawText(this, "你已倒下", 320, 96, new Color("#c83030"), 36, outline: true, align: 1);
        UiKit.DrawText(this, "深渊吞噬了又一个旅人……", 320, 146, UiKit.Muted, 12, outline: true, align: 1);
        var d = Game.I.Data;
        UiKit.DrawText(this, $"到达深度：第 {d.Depth} 层 · 等级 {d.Level} · 击杀 {d.Kills}", 320, 172, UiKit.TextCol, 12, outline: true, align: 1);
    }
}

/// <summary>Pause menu overlay (pauses the scene tree).</summary>
public partial class PauseMenu : Control
{
    public void Build()
    {
        Size = new Vector2(640, 360);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;

        var resume = UiKit.MakeButton("继续游戏", () => Game.I.Ui.Resume(), 140, 26);
        resume.Position = new Vector2(250, 170);
        AddChild(resume);
        var save = UiKit.MakeButton("保存并返回主菜单", () => { Game.I.Ui.Resume(); Game.I.BackToMenu(true); }, 140, 26);
        save.Position = new Vector2(250, 204);
        AddChild(save);
        var quit = UiKit.MakeButton("保存并退出游戏", () =>
        {
            Game.I.Save();
            GetTree().Quit();
        }, 140, 26);
        quit.Position = new Vector2(250, 238);
        AddChild(quit);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.7f));
        UiKit.DrawText(this, "暂 停", 320, 104, UiKit.Gold, 36, outline: true, align: 1);
        UiKit.DrawText(this, "按 Esc 继续游戏", 320, 276, UiKit.Muted, 12, outline: true, align: 1);
    }
}


/// <summary>Shown once when the depth-3 boss is defeated.</summary>
public partial class VictoryScreen : Control
{
    public void Build()
    {
        Size = new Vector2(640, 360);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;

        var cont = UiKit.MakeButton("继续深入", () => Game.I.Ui.HideVictory(), 130, 26);
        cont.Position = new Vector2(255, 236);
        AddChild(cont);
        var menu = UiKit.MakeButton("返回主菜单", () =>
        {
            Game.I.Ui.HideVictory();
            Game.I.BackToMenu(true);
        }, 130, 26);
        menu.Position = new Vector2(255, 270);
        AddChild(menu);
    }

    public override void _Draw()
    {
        var d = Game.I.Data;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.03f, 0.02f, 0.05f, 0.84f));
        UiKit.DrawText(this, "灰烬守望者已被击败", 322, 72, new Color(0.02f, 0.01f, 0.03f, 0.9f), 24, false, 1);
        UiKit.DrawText(this, "灰烬守望者已被击败", 320, 70, UiKit.Gold, 24, outline: true, align: 1);
        UiKit.DrawText(this, "深渊的封印松动了一角，但更深处的低语仍在回荡……", 320, 110, UiKit.Muted, 12, outline: true, align: 1);

        var rect = new Rect2(210, 134, 220, 88);
        DrawStyleBox(UiKit.Style("ui/panel_dark.png", 8, 4), rect);
        int mins = (int)(d.PlayTime / 60f);
        int secs = (int)(d.PlayTime % 60f);
        UiKit.DrawText(this, $"到达深度    第 {d.Depth} 层", 320, 144, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, $"角色等级    {d.Level} 级", 320, 160, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, $"击杀敌人    {d.Kills}", 320, 176, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, $"冒险用时    {mins} 分 {secs} 秒", 320, 192, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, "你可以继续深入无尽的地牢，或返回主菜单。", 320, 314, UiKit.Muted, 12, outline: true, align: 1);
    }
}
