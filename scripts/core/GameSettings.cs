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

    public static void Load()
    {
        var cf = new ConfigFile();
        if (cf.Load(Path) != Error.Ok) return;
        MusicVolume = Mathf.Clamp((float)cf.GetValue("audio", "music", MusicVolume), 0f, 1f);
        SfxVolume = Mathf.Clamp((float)cf.GetValue("audio", "sfx", SfxVolume), 0f, 1f);
        Fullscreen = (bool)cf.GetValue("display", "fullscreen", Fullscreen);
        AutoPotion = (bool)cf.GetValue("gameplay", "auto_potion", AutoPotion);
    }

    public static void Save()
    {
        var cf = new ConfigFile();
        cf.SetValue("audio", "music", MusicVolume);
        cf.SetValue("audio", "sfx", SfxVolume);
        cf.SetValue("display", "fullscreen", Fullscreen);
        cf.SetValue("gameplay", "auto_potion", AutoPotion);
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
        if (Fullscreen)
        {
            // Match the actual desktop resolution so fractional canvas_items stretching fills
            // the whole screen regardless of the 1280x720 window override.
            int screen = (int)DisplayServer.ScreenOfMainWindow;
            var res = DisplayServer.ScreenGetSize(screen);
            if (res.X > 0 && res.Y > 0 && DisplayServer.WindowGetSize() != res)
                DisplayServer.WindowSetSize(res);
        }
        else if (DisplayServer.WindowGetSize() != new Vector2I(1280, 720))
        {
            DisplayServer.WindowSetSize(new Vector2I(1280, 720));
        }
    }
}
