using Godot;

namespace AshenDepths;

/// <summary>Persisted user settings (audio volumes, fullscreen) stored in user://settings.cfg.</summary>
public static class GameSettings
{
    public const string Path = "user://settings.cfg";

    public static float MusicVolume = 0.7f;
    public static float SfxVolume = 1.0f;
    public static bool Fullscreen = false;
    public static bool AutoPotion = false;
    public static int LastSlot = 0;

    public static void Load()
    {
        var cf = new ConfigFile();
        if (cf.Load(Path) != Error.Ok) return;
        MusicVolume = Mathf.Clamp((float)cf.GetValue("audio", "music", MusicVolume), 0f, 1f);
        SfxVolume = Mathf.Clamp((float)cf.GetValue("audio", "sfx", SfxVolume), 0f, 1f);
        Fullscreen = (bool)cf.GetValue("display", "fullscreen", Fullscreen);
        AutoPotion = (bool)cf.GetValue("gameplay", "auto_potion", AutoPotion);
        LastSlot = Mathf.Clamp((int)cf.GetValue("gameplay", "last_slot", LastSlot), 0, 2);
    }

    public static void Save()
    {
        var cf = new ConfigFile();
        cf.SetValue("audio", "music", MusicVolume);
        cf.SetValue("audio", "sfx", SfxVolume);
        cf.SetValue("display", "fullscreen", Fullscreen);
        cf.SetValue("gameplay", "auto_potion", AutoPotion);
        cf.SetValue("gameplay", "last_slot", LastSlot);
        cf.Save(Path);
    }

    public static void ApplyAudio()
    {
        AudioManager.I?.SetBusLinear("Music", MusicVolume);
        AudioManager.I?.SetBusLinear("Sfx", SfxVolume);
    }

    public static void ApplyWindow()
    {
        if (DisplayServer.GetName() == "headless") return;
        var want = Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
        if (DisplayServer.WindowGetMode() != want) DisplayServer.WindowSetMode(want);
        // Fullscreen now renders at the monitor's native resolution (e.g. 1920x1080) and
        // canvas_items + aspect "ignore" stretches the canvas to fill the whole screen.
        if (!Fullscreen && DisplayServer.WindowGetSize() != new Vector2I(1280, 720))
            DisplayServer.WindowSetSize(new Vector2I(1280, 720));
    }
}
