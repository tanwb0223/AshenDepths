using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Dialogue panel (v2 spec): paused dialogue box with speaker portrait, name/title,
/// wrapped text (2 lines per page, pagination), up to 3 option buttons above the box,
/// keyboard 1-3 / Space / Enter / Esc support. All content comes from data/story.json.
/// </summary>
public partial class DialoguePanel : Control
{
    private const float BoxX = 30, BoxY = 212, BoxW = 580, BoxH = 132;
    private const float TextX = 108, TextY = 256, TextW = 488, LineH = 15;
    private const int TextSize = 12;
    private const int LinesPerPage = 2, MaxOptions = 3;
    private static readonly Rect2 BoxRect = new(BoxX, BoxY, BoxW, BoxH);
    private static readonly Rect2 PortraitRect = new(42, 224, 56, 64);

    public string CurrentNpcId { get; private set; } = "";
    private System.Action _onAutoClose;
    public bool IsAuto { get; private set; }
    /// <summary>Story-critical auto dialogue (the ending choice): Esc cannot dismiss it.</summary>
    public bool LockClose { get; private set; }
    private Npc _npc;
    private NpcDef _def;
    private DialogueNodeDef _node;
    private string _nodeId = "";
    private List<string> _pages = new();
    private int _page;
    private readonly List<DialogueOptionDef> _shownOptions = new();
    private Rect2[] _optionRects = new Rect2[MaxOptions];
    private int _hoverOption = -1;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
    }

    // ------------------------------------------------------------------ flow

    /// <summary>Starts an automatic (non-NPC) dialogue, e.g. boss death lines or the ending intro.</summary>
    public void BeginNode(string nodeId, string speakerNpcId, System.Action onClose = null, bool lockClose = false)
    {
        _npc = null;
        IsAuto = true;
        LockClose = lockClose;
        _def = DataRegistry.Npc(speakerNpcId);
        CurrentNpcId = "";
        _onAutoClose = onClose;
        _hoverOption = -1;
        EnterNode(nodeId);
        if (_node == null) { IsAuto = false; return; }
        Visible = true;
        AudioManager.I?.PlaySfx("select", -10f, 0.03f);
        QueueRedraw();
    }

    public void Begin(Npc npc)
    {
        if (npc == null || npc.Def == null) return;
        _npc = npc;
        _def = npc.Def;
        IsAuto = false;
        LockClose = false;
        _onAutoClose = null;
        CurrentNpcId = _def.Id;
        string entry = Story.ResolveGreeting(_def);
        if (string.IsNullOrEmpty(entry))
        {
            GD.PrintErr($"[Story] NPC {_def.Id} has no greeting entry");
            return;
        }
        _hoverOption = -1;
        EnterNode(entry);
        if (_node == null) return;
        Visible = true;
        AudioManager.I?.PlaySfx("select", -10f, 0.03f);
        QueueRedraw();
    }

    private void EnterNode(string id)
    {
        _node = null;
        _nodeId = "";
        _pages.Clear();
        _page = 0;
        _shownOptions.Clear();
        if (string.IsNullOrEmpty(id)) return;
        var def = DataRegistry.Dialogue(id);
        if (def == null)
        {
            GD.PrintErr($"[Story] Missing dialogue node: {id}");
            return;
        }
        // `once` nodes: skip to next on repeat visits
        if (def.Once && Story.HasFlag("dlg:" + id))
        {
            if (!string.IsNullOrEmpty(def.Next)) { EnterNode(def.Next); return; }
            return;
        }
        if (def.Once) Story.SetFlag("dlg:" + id);
        // node-level actions run on entry (before display)
        if (def.Actions != null && def.Actions.Count > 0)
        {
            string ctrl = Story.RunActions(def.Actions, _npc);
            if (HandleControl(ctrl)) return;
        }
        _node = def;
        _nodeId = id;
        _pages = UiKit.WrapText(def.Text ?? "", TextW, TextSize);
        if (_pages.Count == 0) _pages.Add("");
        // options only on the last page
        if (def.Options != null)
        {
            foreach (var o in def.Options)
            {
                if (o == null) continue;
                if (!Story.EvalWhen(o.When, _def?.Id)) continue;
                _shownOptions.Add(o);
                if (_shownOptions.Count >= MaxOptions) break;
            }
        }
    }

    private int PageCount => _pages.Count == 0 ? 1 : (_pages.Count + LinesPerPage - 1) / LinesPerPage;
    private bool OnLastPage => _page >= PageCount - 1;

    /// <summary>Advances: flips pages first; on the last page goes to next / closes. Returns true if closed.</summary>
    private bool Advance()
    {
        if (_node == null) { Close(); return true; }
        if (!OnLastPage)
        {
            _page++;
            AudioManager.I?.PlaySfx("ui_click", -12f, 0.03f);
            QueueRedraw();
            return false;
        }
        if (_shownOptions.Count > 0) return false;
        string next = _node.Next;
        if (string.IsNullOrEmpty(next)) { Close(); return true; }
        EnterNode(next);
        if (_node == null) { Close(); return true; }
        QueueRedraw();
        return false;
    }

    private void Choose(int index)
    {
        if (index < 0 || index >= _shownOptions.Count) return;
        var opt = _shownOptions[index];
        AudioManager.I?.PlaySfx("ui_click", -8f, 0.03f);
        string ctrl = Story.RunActions(opt.Actions, _npc);
        if (HandleControl(ctrl)) return;
        string next = opt.Next;
        if (string.IsNullOrEmpty(next)) { Close(); return; }
        EnterNode(next);
        if (_node == null) { Close(); return; }
        _hoverOption = -1;
        QueueRedraw();
    }

    /// <summary>Handles control actions (shop/craft/ending). Returns true when the dialogue was closed.</summary>
    private bool HandleControl(string ctrl)
    {
        if (string.IsNullOrEmpty(ctrl)) return false;
        var ui = Game.I?.Ui;
        if (ctrl.StartsWith("shop:"))
        {
            string shopNpc = ctrl.Substring(5);
            CloseInternal(keepPaused: true);
            ui?.OpenShop(shopNpc);
            return true;
        }
        if (ctrl == "craft")
        {
            CloseInternal(keepPaused: true);
            ui?.OpenCraftFromDialogue();
            return true;
        }
        if (ctrl == "ending")
        {
            CloseInternal(keepPaused: true);
            ui?.ShowEnding();
            return true;
        }
        return false;
    }

    /// <summary>Development/test helper: choose option by index.</summary>
    public void DebugChoose(int index) { if (Visible) Choose(index); }
    /// <summary>Development/test helper: advance dialogue one step.</summary>
    public void DebugAdvance() { if (Visible) Advance(); }
    /// <summary>Development/test helper: mirrors the Esc key path (locked ending dialogue ignores it).</summary>
    public bool DebugEscape()
    {
        if (!Visible || LockClose) return false;
        Close();
        return true;
    }

    public void Close()
    {
        if (!Visible && string.IsNullOrEmpty(CurrentNpcId)) return;
        CloseInternal(keepPaused: false);
    }

    private void CloseInternal(bool keepPaused)
    {
        if (Visible) AudioManager.I?.PlaySfx("ui_click", -10f, 0.03f);
        if (!string.IsNullOrEmpty(CurrentNpcId)) Story.OnDialogueClosed(CurrentNpcId);
        CurrentNpcId = "";
        _npc = null;
        _def = null;
        _node = null;
        _nodeId = "";
        _pages.Clear();
        _shownOptions.Clear();
        _hoverOption = -1;
        Visible = false;
        if (!keepPaused && IsInsideTree()) GetTree().Paused = false;
        var cb = _onAutoClose;
        _onAutoClose = null;
        bool wasAuto = IsAuto;
        IsAuto = false;
        LockClose = false;
        QueueRedraw();
        if (wasAuto && cb != null && IsInsideTree()) cb();
    }

    // ------------------------------------------------------------------ update

    public override void _Process(double delta)
    {
        if (!Visible) return;
        // recompute option hover (buttons sit above the box)
        Vector2 m = GetLocalMousePosition();
        int hov = -1;
        for (int i = 0; i < _shownOptions.Count && i < MaxOptions; i++)
            if (_optionRects[i].HasPoint(m)) hov = i;
        if (hov != _hoverOption)
        {
            _hoverOption = hov;
            if (hov >= 0) AudioManager.I?.PlaySfx("ui_hover", -14f, 0.02f);
        }
        QueueRedraw();
    }

    private void LayoutOptions()
    {
        int n = _shownOptions.Count;
        for (int i = 0; i < n && i < MaxOptions; i++)
        {
            // i from top to bottom; n buttons stacked upward from y=204
            float y = 204 - (n - i) * 24;
            _optionRects[i] = new Rect2(190, y, 260, 20);
        }
    }

    public override void _Draw()
    {
        if (!Visible) return;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.55f));

        // ---- dialogue box (9-patch dark panel) ----
        UiKit.DrawBox(this, "ui/panel_dark.png", BoxRect, 8);
        DrawRect(new Rect2(BoxX + 4, BoxY + 4, BoxW - 8, 1), new Color(0.3f, 0.27f, 0.42f, 0.7f));

        string speaker = _node?.Speaker ?? "";
        bool narration = string.IsNullOrEmpty(speaker);
        if (!narration)
        {
            if (_def == null) _def = DataRegistry.Npc(speaker);
            // portrait frame
            DrawRect(PortraitRect, new Color("#0a0810"));
            DrawRect(new Rect2(PortraitRect.Position.X, PortraitRect.Position.Y, PortraitRect.Size.X, 1), new Color("#3a3450"));
            DrawRect(new Rect2(PortraitRect.Position.X, PortraitRect.End.Y - 1, PortraitRect.Size.X, 1), new Color("#3a3450"));
            DrawRect(new Rect2(PortraitRect.Position.X, PortraitRect.Position.Y, 1, PortraitRect.Size.Y), new Color("#3a3450"));
            DrawRect(new Rect2(PortraitRect.End.X - 1, PortraitRect.Position.Y, 1, PortraitRect.Size.Y), new Color("#3a3450"));
            var npcDef = DataRegistry.Npc(speaker);
            if (npcDef != null)
            {
                var tex = NpcSprite.Get(npcDef);
                // first frame 24x32 scaled 2x -> 48x64 centered
                DrawTextureRectRegion(tex, new Rect2(PortraitRect.Position.X + 4, PortraitRect.Position.Y, 48, 64), new Rect2(0, 0, 48, 64));
            }
            else
            {
                UiKit.DrawText(this, speaker.Substring(0, 1), PortraitRect.Position.X + 28, PortraitRect.Position.Y + 22, UiKit.Gold, 20, false, 1);
            }
            if (_def != null)
            {
                UiKit.DrawText(this, _def.Name, 108, 222, UiKit.Gold, 14, true);
                UiKit.DrawText(this, _def.Title ?? "", 108, 240, UiKit.Muted, 10, false);
            }
        }

        // ---- text (2 lines per page; centered vertically for single-line narration) ----
        float tx = narration ? 48f : TextX;
        float ty = narration ? 232f : TextY;
        Color tc = narration ? new Color("#c8c4d8") : UiKit.TextCol;
        int start = _page * LinesPerPage;
        int lineCount = 0;
        for (int i = 0; i < LinesPerPage; i++)
        {
            int li = start + i;
            if (li >= _pages.Count) break;
            lineCount++;
        }
        if (lineCount == 1) ty += 10f;
        for (int i = 0; i < lineCount; i++)
        {
            int li = start + i;
            UiKit.DrawText(this, _pages[li], tx, ty + i * LineH, tc, TextSize, false);
        }

        // ---- options (above the box) ----
        LayoutOptions();
        for (int i = 0; i < _shownOptions.Count && i < MaxOptions; i++)
        {
            var r = _optionRects[i];
            bool hov = _hoverOption == i;
            UiKit.DrawBox(this, hov ? "ui/button_hover.png" : "ui/button.png", r, 8);
            string label = $"{i + 1}  {_shownOptions[i].Text}";
            UiKit.DrawText(this, label, r.Position.X + 8, r.Position.Y + 4, hov ? new Color("#fff2c0") : new Color("#e8e0cc"), 12, false);
        }

        // ---- footer hint ----
        string hint = _shownOptions.Count > 0 && OnLastPage ? "1-3 选择 · Esc 离开" : "点击 / 空格 继续 · Esc 离开";
        UiKit.DrawText(this, hint, 596, 326, UiKit.Muted, 10, false, 2);
        if (PageCount > 1)
            UiKit.DrawText(this, $"{_page + 1}/{PageCount}", 596, 240, UiKit.Muted, 10, false, 2);
    }

    // ------------------------------------------------------------------ input

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            Vector2 p = mb.Position;
            for (int i = 0; i < _shownOptions.Count && i < MaxOptions; i++)
            {
                if (_optionRects[i].HasPoint(p)) { Choose(i); AcceptEvent(); return; }
            }
            Advance();
            AcceptEvent();
            AcceptEvent();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventKey k && k.Pressed && !k.Echo)
        {
            Key key = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
            if (key == Key.Escape) { if (!LockClose) Close(); GetViewport().SetInputAsHandled(); return; }
            if (key == Key.Space || key == Key.Enter || key == Key.KpEnter)
            {
                Advance();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (OnLastPage && _shownOptions.Count > 0)
            {
                if (key == Key.Key1) { Choose(0); GetViewport().SetInputAsHandled(); return; }
                if (key == Key.Key2) { Choose(1); GetViewport().SetInputAsHandled(); return; }
                if (key == Key.Key3) { Choose(2); GetViewport().SetInputAsHandled(); return; }
            }
        }
    }
}
