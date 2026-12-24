using Godot;

namespace AshenDepths;

public partial class Main : Node
{
    public override void _Ready()
    {
        Game.I.Boot(this);
        Input.SetCustomMouseCursor(UiKit.Tex("ui/cursor.png"), Input.CursorShape.Arrow, new Vector2(1, 1));
        if (DevHarness.HasArgs())
        {
            AddChild(new DevHarness { Name = "DevHarness", ProcessMode = ProcessModeEnum.Always });
        }
    }
}
