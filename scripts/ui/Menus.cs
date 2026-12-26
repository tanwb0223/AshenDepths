using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Title screen with animated embers, class selection and main buttons.</summary>
public partial class MainMenu : Control
{
    private Button _continue, _new, _rush, _roles, _settings, _quit, _confirmYes, _confirmNo, _back, _difficulty;
    private Button _slotPlay, _slotDelete, _slotBack;
    private readonly List<Button> _classButtons = new();
    private bool _hasSave;
    private bool _confirming;
    private bool _classSelecting;
    private bool _slotSelecting;
    private bool _slotDeleteArmed;
    private bool _newSlotPending;
    private int _prevSlotBeforeNew;
    private int _slotSelected;
    private readonly SaveData[] _slotPreview = new SaveData[Game.SlotCount];
    private static Rect2 SlotCardRect(int i) => new(44 + i * 184, 56, 172, 206);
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

        _continue = UiKit.MakeButton("继续旅程", () => Game.I.ContinueGame(), 120, 24);
        _continue.Position = new Vector2(260, 188);
        AddChild(_continue);

        _new = UiKit.MakeButton("新的旅程", OnNewGame, 120, 24);
        _new.Position = new Vector2(260, 220);
        AddChild(_new);

        _rush = UiKit.MakeButton("试炼塔", () => Game.I.StartBossRush(), 120, 24);
        _rush.Position = new Vector2(260, 246);
        AddChild(_rush);

        _roles = UiKit.MakeButton("角色存档", OpenSlotSelect, 120, 24);
        _roles.Position = new Vector2(260, 246);
        AddChild(_roles);

        _difficulty = UiKit.MakeButton("难度选择", () => Game.I.Ui.OpenDifficulty(false), 120, 24);
        _difficulty.Position = new Vector2(260, 252);
        AddChild(_difficulty);

        _settings = UiKit.MakeButton("设置", () => Game.I.Ui.OpenSettings(), 120, 24);
        _settings.Position = new Vector2(260, 250);
        AddChild(_settings);

        _quit = UiKit.MakeButton("退出游戏", () => Game.I.QuitGame(), 120, 24);
        _quit.Position = new Vector2(260, 280);
        AddChild(_quit);

        _confirmYes = UiKit.MakeButton("确认覆盖", () =>
        {
            _confirming = false;
            ShowClassSelect(true);
        }, 100, 26);
        _confirmYes.Position = new Vector2(200, 202);
        _confirmYes.Visible = false;
        AddChild(_confirmYes);

        _confirmNo = UiKit.MakeButton("取消", () => SetConfirm(false), 100, 26);
        _confirmNo.Position = new Vector2(340, 202);
        _confirmNo.Visible = false;
        AddChild(_confirmNo);

        // class selection buttons (one per class, laid out over the class cards)
        var classes = DataRegistry.Classes;
        for (int i = 0; i < classes.Count && i < 3; i++)
        {
            var cls = classes[i];
            string cid = cls.Id;
            var b = UiKit.MakeButton(cls.Name, () => ChooseClass(cid), 144, 24);
            b.Position = new Vector2(48 + i * 200, 292);
            b.Visible = false;
            AddChild(b);
            _classButtons.Add(b);
        }

        _back = UiKit.MakeButton("返回", () => ShowClassSelect(false), 64, 22);
        _back.Position = new Vector2(560, 16);
        _back.Visible = false;
        AddChild(_back);

        // character slot panel buttons
        _slotPlay = UiKit.MakeButton("继续角色", SlotPlayPressed, 110, 24);
        _slotPlay.Position = new Vector2(118, 282);
        _slotPlay.Visible = false;
        AddChild(_slotPlay);
        _slotDelete = UiKit.MakeButton("删除存档", SlotDeletePressed, 110, 24);
        _slotDelete.Position = new Vector2(266, 282);
        _slotDelete.Visible = false;
        AddChild(_slotDelete);
        _slotBack = UiKit.MakeButton("返回", CloseSlotSelect, 64, 22);
        _slotBack.Position = new Vector2(560, 14);
        _slotBack.Visible = false;
        AddChild(_slotBack);
    }

    public void OpenSlotSelect()
    {
        _slotSelecting = true;
        _confirming = false;
        _classSelecting = false;
        _slotDeleteArmed = false;
        _slotSelected = Game.I.ActiveSlot;
        RefreshSlotPreviews();
        RefreshButtons();
        QueueRedraw();
    }

    private void RefreshSlotPreviews()
    {
        for (int i = 0; i < Game.SlotCount; i++) _slotPreview[i] = Game.I.PeekSlot(i);
    }

    public int SlotSelected => _slotSelected;
    public bool SlotSelecting => _slotSelecting;

    /// <summary>Dev/test hook: simulates clicking a character card (selection only, no commit).</summary>
    public void DebugSelectSlotCard(int slot)
    {
        if (slot < 0 || slot >= Game.SlotCount) return;
        _slotSelected = slot;
        _slotDeleteArmed = false;
        _slotDelete.Text = "删除存档";
        RefreshSlotButtons();
        QueueRedraw();
    }

    /// <summary>Dev/test hook: clicks 继续角色 / 新的角色 for the selected card.</summary>
    public void DebugPressSlotPlay() => SlotPlayPressed();

    /// <summary>Dev/test hook: closes the slot panel like 返回 / Esc.</summary>
    public void DebugCloseSlotSelect() => CloseSlotSelect();

    private void CloseSlotSelect()
    {
        _slotSelecting = false;
        _slotDeleteArmed = false;
        SetHasSave(Game.I.SlotHasSave(Game.I.ActiveSlot));
    }

    private void SlotPlayPressed()
    {
        int slot = Mathf.Clamp(_slotSelected, 0, Game.SlotCount - 1);
        int prev = Game.I.ActiveSlot;
        // Selecting a card only changes _slotSelected; the active slot is committed here,
        // when the player actually chooses to continue or start a character in that slot.
        Game.I.SelectSlot(slot);
        if (Game.I.SlotHasSave(slot))
        {
            _slotSelecting = false;
            _classSelecting = false;
            _confirming = false;
            Game.I.ContinueGame();
            return;
        }
        _slotSelecting = false;
        _prevSlotBeforeNew = prev;
        _newSlotPending = true;
        ShowClassSelect(true);
    }

    private void SlotDeletePressed()
    {
        int slot = Mathf.Clamp(_slotSelected, 0, Game.SlotCount - 1);
        if (!Game.I.SlotHasSave(slot)) return;
        if (!_slotDeleteArmed)
        {
            _slotDeleteArmed = true;
            _slotDelete.Text = "确认删除？";
            AudioManager.I?.PlaySfx("ui_click", -8f);
            QueueRedraw();
            return;
        }
        Game.I.DeleteSlot(slot);
        _slotDeleteArmed = false;
        _slotDelete.Text = "删除存档";
        AudioManager.I?.PlaySfx("error", -8f);
        RefreshSlotPreviews();
        RefreshButtons();
        QueueRedraw();
    }

    private void RefreshSlotButtons()
    {
        int slot = Mathf.Clamp(_slotSelected, 0, Game.SlotCount - 1);
        bool occupied = _slotPreview[slot] != null || Game.I.SlotHasSave(slot);
        _slotPlay.Text = occupied ? "继续角色" : "新的角色";
        _slotDelete.Visible = _slotSelecting && occupied;
        _slotPlay.Visible = _slotSelecting;
        _slotBack.Visible = _slotSelecting;
        if (!_slotDeleteArmed) _slotDelete.Text = "删除存档";
    }

    public void OnNewGame()
    {
        // "新的旅程" must never silently overwrite an existing character: when there is a free
        // slot, switch to it first (the save is written to the new slot only); when all slots
        // are occupied, ask for explicit confirmation before overwriting the current one.
        if (!Game.I.HasSave())
        {
            ShowClassSelect(true);
            return;
        }
        int empty = Game.I.FirstEmptySlot();
        if (empty >= 0)
        {
            _prevSlotBeforeNew = Game.I.ActiveSlot;
            _newSlotPending = true;
            Game.I.SelectSlot(empty);
            ShowClassSelect(true);
            return;
        }
        SetConfirm(true);
    }

    private void SetConfirm(bool on)
    {
        _confirming = on;
        _classSelecting = false;
        RefreshButtons();
        QueueRedraw();
    }

    public void OpenClassSelect() => ShowClassSelect(true);

    /// <summary>Dev/test hook: cancels the class-select screen like pressing Esc.</summary>
    public void CancelClassSelect() => ShowClassSelect(false);

    public bool ClassSelecting => _classSelecting;
    public bool ConfirmingOverwrite => _confirming;

    private void ShowClassSelect(bool on)
    {
        _classSelecting = on;
        _confirming = false;
        _slotSelecting = false;
        if (!on && _newSlotPending)
        {
            // cancelled after "新的旅程" switched to an empty slot: go back to the previous one
            _newSlotPending = false;
            if (_prevSlotBeforeNew >= 0 && _prevSlotBeforeNew < Game.SlotCount && _prevSlotBeforeNew != Game.I.ActiveSlot)
                Game.I.SelectSlot(_prevSlotBeforeNew);
        }
        RefreshButtons();
        QueueRedraw();
    }

    private void ChooseClass(string classId)
    {
        _classSelecting = false;
        _newSlotPending = false;
        RefreshButtons();
        Game.I.StartNewGame(classId);
    }

    private void RefreshButtons()
    {
        bool main = !_confirming && !_classSelecting && !_slotSelecting;
        _continue.Visible = main && _hasSave;
        _new.Visible = main;
        _rush.Visible = main;
        _roles.Visible = main;
        _settings.Visible = main;
        _quit.Visible = main;
        _difficulty.Visible = main;
        _confirmYes.Visible = _confirming;
        _confirmNo.Visible = _confirming;
        _back.Visible = _classSelecting;
        foreach (var b in _classButtons) b.Visible = _classSelecting;
        RefreshSlotButtons();
    }

    public void SetHasSave(bool v)
    {
        _hasSave = v;
        _confirming = false;
        _classSelecting = false;
        RefreshButtons();
        if (v)
        {
            // 7 buttons: 24px tall, 25px pitch, last bottom = 318 (footer starts at 322)
            _continue.Position = new Vector2(260, 144);
            _new.Position = new Vector2(260, 169);
            _roles.Position = new Vector2(260, 194);
            _rush.Position = new Vector2(260, 219);
            _difficulty.Position = new Vector2(260, 244);
            _settings.Position = new Vector2(260, 269);
            _quit.Position = new Vector2(260, 294);
        }
        else
        {
            _new.Position = new Vector2(260, 156);
            _roles.Position = new Vector2(260, 181);
            _rush.Position = new Vector2(260, 206);
            _difficulty.Position = new Vector2(260, 231);
            _settings.Position = new Vector2(260, 256);
            _quit.Position = new Vector2(260, 281);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (_slotSelecting && @event is InputEventMouseButton smb && smb.Pressed && smb.ButtonIndex == MouseButton.Left)
        {
            Vector2 lm = GetLocalMousePosition();
            for (int i = 0; i < Game.SlotCount; i++)
            {
                if (!SlotCardRect(i).HasPoint(lm)) continue;
                _slotSelected = i;
                // Do NOT call Game.I.SelectSlot here: browsing cards must not switch the active
                // slot until the player commits via 继续角色 / 新的角色.
                _slotDeleteArmed = false;
                _slotDelete.Text = "删除存档";
                RefreshSlotButtons();
                AudioManager.I?.PlaySfx("ui_click", -8f);
                QueueRedraw();
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if (!(_confirming || _classSelecting || _slotSelecting)) return;
        if (@event is InputEventKey k && k.Pressed && !k.Echo && (k.PhysicalKeycode == Key.Escape || k.Keycode == Key.Escape))
        {
            if (_confirming) SetConfirm(false);
            else if (_slotSelecting) CloseSlotSelect();
            else ShowClassSelect(false);
            GetViewport().SetInputAsHandled();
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
        if (_classSelecting)
        {
            DrawClassSelect();
            return;
        }
        if (_slotSelecting)
        {
            DrawSlotSelect();
            return;
        }
        DrawTextureRect(UiKit.Tex("ui/title_bg.png"), new Rect2(0, 0, 640, 360), false);
        foreach (var e in _embers)
        {
            float a = 0.45f + 0.4f * Mathf.Sin(_t * 3f + e.Phase);
            DrawRect(new Rect2(Mathf.Round(e.Pos.X), Mathf.Round(e.Pos.Y), e.Size, e.Size), new Color(e.Color.R, e.Color.G, e.Color.B, a));
        }

        // title
        UiKit.DrawText(this, "灰烬深渊", 323, 63, new Color(0.02f, 0.01f, 0.04f, 0.9f), 48, false, 1);
        UiKit.DrawText(this, "灰烬深渊", 320, 60, new Color("#f2d16b"), 48, outline: true, align: 1);
        DrawRect(new Rect2(220, 118, 200, 1), new Color(0.55f, 0.45f, 0.25f, 0.9f));
        DrawRect(new Rect2(260, 120, 120, 1), new Color(0.3f, 0.24f, 0.14f, 0.8f));
        UiKit.DrawText(this, "A S H E N   D E P T H S", 320, 124, new Color("#c8a860"), 12, outline: true, align: 1);

        UiKit.DrawText(this, "WASD/点击 移动 · 点击敌人攻击 · 1-0 技能 · Q 药水", 320, 322, new Color("#b0acc0"), 12, outline: true, align: 1);
        UiKit.DrawText(this, "I 背包 · C 角色 · K 技能树 · F 锻造 · G 宝石 · J 任务 · U 成就 · B 图鉴", 320, 338, new Color("#7a768c"), 12, outline: true, align: 1);
        UiKit.DrawText(this, "像素 ARPG · 全部美术与音频由 AI 生成", 320, 350, new Color("#56526a"), 12, align: 1);

        if (_confirming)
        {
            DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.72f));
            var box = new Rect2(160, 132, 320, 116);
            UiKit.DrawBox(this, "ui/panel_dark.png", box, 8);
            UiKit.DrawText(this, "已有存档", 320, 146, UiKit.Gold, 16, outline: true, align: 1);
            UiKit.DrawText(this, "所有 3 个角色槽位均已占用；继续将覆盖当前角色存档", 320, 172, UiKit.TextCol, 12, false, 1);
            UiKit.DrawText(this, $"当前槽位：存档 {Game.I.ActiveSlot + 1}（可在「角色存档」中删除其他槽位）", 320, 188, UiKit.Muted, 12, false, 1);
        }
    }

    private void DrawClassSelect()
    {
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.025f, 0.02f, 0.045f, 0.97f));
        UiKit.DrawText(this, "选 择 职 业", 320, 12, UiKit.Gold, 24, outline: true, align: 1);
        var classes = DataRegistry.Classes;
        for (int i = 0; i < classes.Count && i < 3; i++)
        {
            var cls = classes[i];
            var card = new Rect2(30 + i * 200, 48, 180, 284);
            UiKit.DrawBox(this, "ui/panel_dark.png", card, 8);
            Color accent = i == 0 ? new Color("#e06a4a") : i == 1 ? new Color("#7ad7ff") : new Color("#9ae05a");
            DrawRect(new Rect2(card.Position.X + 8, card.Position.Y + 1, card.Size.X - 16, 2), new Color(accent.R, accent.G, accent.B, 0.85f));
            float cx = card.Position.X + card.Size.X / 2f;
            UiKit.DrawText(this, cls.Name, cx, card.Position.Y + 10, accent, 16, false, 1);
            UiKit.DrawText(this, cls.Archetype, cx, card.Position.Y + 32, UiKit.Muted, 12, false, 1);
            float y = card.Position.Y + 52;
            UiKit.DrawText(this, $"主属性：{cls.PrimaryStat}", card.Position.X + 12, y, UiKit.TextCol, 12);
            y += 15;
            UiKit.DrawText(this, $"初始：力{cls.BaseStr} 敏{cls.BaseDex} 体{cls.BaseVit} 精{cls.BaseEnergy}", card.Position.X + 12, y, UiKit.TextCol, 12);
            y += 15;
            UiKit.DrawText(this, $"成长：生命+{cls.HpPerLevel} 法力+{cls.MpPerLevel}/级", card.Position.X + 12, y, UiKit.Muted, 12);
            y += 20;
            UiKit.DrawText(this, "技能树：", card.Position.X + 12, y, UiKit.Gold, 12);
            y += 14;
            foreach (var tree in cls.Trees)
            {
                Color tc = Color.FromHtml(string.IsNullOrEmpty(tree.Color) ? "#c8a860" : tree.Color);
                UiKit.DrawText(this, "· " + tree.Name, card.Position.X + 16, y, tc, 12);
                y += 14;
            }
            y += 8;
            var dlines = (cls.Desc ?? "").Split('\n');
            for (int k = 0; k < dlines.Length && k < 2; k++)
            {
                UiKit.DrawText(this, dlines[k], card.Position.X + 12, y, new Color(0.8f, 0.77f, 0.86f), 12);
                y += 13;
            }
            string starter = cls.StarterSkill != null && DataRegistry.SkillMap.TryGetValue(cls.StarterSkill, out var sd) ? sd.Name : "";
            if (!string.IsNullOrEmpty(starter))
                UiKit.DrawText(this, $"初始技能：{starter}", card.Position.X + 12, card.Position.Y + 232, UiKit.Muted, 12);
        }
        UiKit.DrawText(this, "选择职业后开始新的旅程 · Esc 返回", 320, 340, UiKit.Muted, 12, false, 1);
    }

    private void DrawSlotSelect()
    {
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.025f, 0.02f, 0.045f, 0.97f));
        UiKit.DrawText(this, "角 色 存 档", 320, 14, UiKit.Gold, 24, outline: true, align: 1);
        UiKit.DrawText(this, "点击卡片选择角色 · 每个存档独立记录进度", 320, 42, UiKit.Muted, 10, false, 1);
        for (int i = 0; i < Game.SlotCount; i++)
        {
            var card = SlotCardRect(i);
            bool sel = i == _slotSelected;
            bool active = i == Game.I.ActiveSlot;
            UiKit.DrawBox(this, sel ? "ui/panel.png" : "ui/panel_dark.png", card, 8);
            if (sel)
            {
                var bc = new Color("#f2d16b");
                DrawRect(new Rect2(card.Position.X + 2, card.Position.Y + 2, card.Size.X - 4, 2), bc);
                DrawRect(new Rect2(card.Position.X + 2, card.End.Y - 4, card.Size.X - 4, 2), bc);
            }
            float x = card.Position.X + 12, y = card.Position.Y + 10;
            UiKit.DrawText(this, $"存档 {i + 1}", x, y, sel ? UiKit.Gold : UiKit.TextCol, 14);
            if (active) UiKit.DrawText(this, "● 使用中", card.End.X - 12, y + 2, UiKit.Green, 10, false, 2);
            var d = _slotPreview[i];
            y += 26;
            if (d == null)
            {
                UiKit.DrawText(this, "— 空存档 —", card.Position.X + card.Size.X / 2f, y + 30, UiKit.Muted, 12, false, 1);
                UiKit.DrawText(this, "选择后点击下方按钮", card.Position.X + card.Size.X / 2f, y + 50, new Color(0.48f, 0.45f, 0.56f), 10, false, 1);
                UiKit.DrawText(this, "开始新的旅程", card.Position.X + card.Size.X / 2f, y + 64, new Color(0.48f, 0.45f, 0.56f), 10, false, 1);
                continue;
            }
            var cls = DataRegistry.ClassFor(d.ClassId);
            UiKit.DrawText(this, cls != null ? cls.Name : d.ClassId, x, y, UiKit.Gold, 16);
            y += 22;
            UiKit.DrawText(this, $"等级 {d.Level}  ·  第 {d.Depth} 层", x, y, UiKit.TextCol, 12); y += 16;
            string diffName = DataRegistry.DifficultyMap.TryGetValue(d.Difficulty ?? "normal", out var df) ? df.Name : "普通";
            UiKit.DrawText(this, $"难度：{diffName}", x, y, new Color(0.8f, 0.77f, 0.86f), 12); y += 16;
            UiKit.DrawText(this, $"金币 {d.Gold}  ·  灰烬 {d.Embers}", x, y, UiKit.Muted, 12); y += 16;
            int mins = (int)(d.PlayTime / 60f);
            UiKit.DrawText(this, $"游玩 {mins} 分钟", x, y, UiKit.Muted, 12); y += 16;
            UiKit.DrawText(this, $"成就 {d.Achievements?.Count ?? 0}  ·  最深 {d.MaxDepth} 层", x, y, UiKit.Muted, 12); y += 16;
            if (d.RushBestWave > 0)
                UiKit.DrawText(this, $"试炼塔最佳 第 {d.RushBestWave} 波", x, y, new Color("#ff9a3c"), 12); y += 16;
            UiKit.DrawText(this, d.RushBestWave > 0 ? "" : (d.EndingSeen || d.UnlockedEndless ? "已通关 · 无尽已解锁" : $"进度：第 {d.Chapter}/6 章"), x, y, new Color(0.6f, 0.57f, 0.68f), 12);
        }
        UiKit.DrawText(this, "点击「继续角色」载入存档；空存档点击「新的角色」选择职业后开始", 320, 326, UiKit.Muted, 10, false, 1);
        UiKit.DrawText(this, "删除存档需连续点击两次确认 · Esc 返回", 320, 340, new Color(0.48f, 0.45f, 0.56f), 10, false, 1);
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
        resume.Position = new Vector2(250, 142);
        AddChild(resume);
        var settings = UiKit.MakeButton("设置", () => Game.I.Ui.OpenSettings(), 140, 26);
        settings.Position = new Vector2(250, 172);
        AddChild(settings);
        var diff = UiKit.MakeButton("难度选择", () => Game.I.Ui.OpenDifficulty(true), 140, 26);
        diff.Position = new Vector2(250, 202);
        AddChild(diff);
        var save = UiKit.MakeButton("保存并返回主菜单", () => { Game.I.Ui.Resume(); Game.I.BackToMenu(true); }, 140, 26);
        save.Position = new Vector2(250, 232);
        AddChild(save);
        var quit = UiKit.MakeButton("保存并退出游戏", () => Game.I.QuitGame(), 140, 26);
        quit.Position = new Vector2(250, 262);
        AddChild(quit);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.7f));
        UiKit.DrawText(this, "暂 停", 320, 88, UiKit.Gold, 32, outline: true, align: 1);
        var df = Difficulty.Current;
        UiKit.DrawText(this, $"当前难度：{df.Name}", 320, 120, Color.FromHtml(string.IsNullOrEmpty(df.Color) ? "#ffd84a" : df.Color), 12, outline: true, align: 1);
        UiKit.DrawText(this, "按 Esc 继续游戏", 320, 300, UiKit.Muted, 12, outline: true, align: 1);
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
        var ch = DataRegistry.Chapter(1);
        string title = ch != null ? $"第一章 · {ch.Name}" : "第一章 · 守门之人";
        UiKit.DrawText(this, title, 322, 72, new Color(0.02f, 0.01f, 0.03f, 0.9f), 24, false, 1);
        UiKit.DrawText(this, title, 320, 70, UiKit.Gold, 24, outline: true, align: 1);
        UiKit.DrawText(this, "封印松动了一角——不是裂开，而是被重新点燃。", 320, 110, UiKit.Muted, 12, outline: true, align: 1);

        var rect = new Rect2(210, 134, 220, 88);
        UiKit.DrawBox(this, "ui/panel_dark.png", rect, 8);
        int mins = (int)(d.PlayTime / 60f);
        int secs = (int)(d.PlayTime % 60f);
        UiKit.DrawText(this, $"到达深度    第 {d.Depth} 层", 320, 144, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, $"角色等级    {d.Level} 级", 320, 160, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, $"击杀敌人    {d.Kills}", 320, 176, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, $"冒险用时    {mins} 分 {secs} 秒", 320, 192, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, "你可以继续深入无尽的地牢，或返回主菜单。", 320, 314, UiKit.Muted, 12, outline: true, align: 1);
    }
}

/// <summary>True ending screen (chapter 5 finale): ending choice flavour + stats + endless unlock.</summary>
public partial class EndingScreen : Control
{
    public void Build()
    {
        Size = new Vector2(640, 360);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;

        var cont = UiKit.MakeButton("继续深入（无尽）", () => Game.I.Ui.HideEnding(), 140, 26);
        cont.Position = new Vector2(250, 252);
        AddChild(cont);
        var menu = UiKit.MakeButton("返回主菜单", () =>
        {
            Game.I.Ui.HideEnding();
            Game.I.BackToMenu(true);
        }, 140, 26);
        menu.Position = new Vector2(250, 284);
        AddChild(menu);
    }

    public override void _Draw()
    {
        if (!Visible) return;
        var d = Game.I.Data;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.015f, 0.03f, 0.9f));
        UiKit.DrawText(this, "灰 烬 已 冷", 322, 54, new Color(0.02f, 0.01f, 0.03f, 0.9f), 32, false, 1);
        UiKit.DrawText(this, "灰 烬 已 冷", 320, 52, UiKit.Gold, 32, outline: true, align: 1);
        UiKit.DrawText(this, "终章 · 灰烬之王", 320, 96, new Color("#c8a860"), 12, outline: true, align: 1);

        string choice = Story.FlagValue("ending_choice");
        string epilogue = choice == "flame"
            ? "你留了下来。火没有熄——只是换了一个人看着它。"
            : "你走出深渊时，身后再没有火光。风里只剩灰烬的味道。";
        UiKit.DrawText(this, epilogue, 320, 122, new Color("#d8d4c8"), 12, outline: true, align: 1);

        var rect = new Rect2(190, 146, 260, 92);
        UiKit.DrawBox(this, "ui/panel_dark.png", rect, 8);
        int mins = (int)(d.PlayTime / 60f);
        int secs = (int)(d.PlayTime % 60f);
        UiKit.DrawText(this, $"到达深度    第 {d.Depth} 层", 320, 156, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, $"角色等级    {d.Level} 级", 320, 172, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, $"击杀敌人    {d.Kills}", 320, 188, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, $"冒险用时    {mins} 分 {secs} 秒", 320, 204, UiKit.TextCol, 12, false, 1);
        UiKit.DrawText(this, $"已选结局    {(choice == "flame" ? "接过火种" : "熄灭余烬")}", 320, 220, UiKit.Gold, 12, false, 1);

        UiKit.DrawText(this, "无尽模式已解锁：余烬循环。", 320, 336, UiKit.Muted, 12, outline: true, align: 1);
    }
}
