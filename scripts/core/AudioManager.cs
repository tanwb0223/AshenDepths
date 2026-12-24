using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Autoload: pooled SFX playback and crossfading music loops.</summary>
public partial class AudioManager : Node
{
    public static AudioManager I;

    private readonly Dictionary<string, AudioStream> _sfx = new();
    private readonly List<AudioStreamPlayer> _pool = new();
    private int _poolIdx;
    private AudioStreamPlayer _musicA, _musicB;
    private bool _aActive = true;
    private string _curMusic = "";
    private float _musicTargetDb = -7f;
    private float _fadeSpeed = 1.2f;
    private const int PoolSize = 14;

    public override void _Ready()
    {
        I = this;
        ProcessMode = ProcessModeEnum.Always;
        EnsureBus("Music");
        EnsureBus("Sfx");
        GameSettings.ApplyAudio();

        for (int i = 0; i < PoolSize; i++)
        {
            var p = new AudioStreamPlayer { Bus = "Sfx", ProcessMode = ProcessModeEnum.Always };
            AddChild(p);
            _pool.Add(p);
        }
        _musicA = new AudioStreamPlayer { Bus = "Music", ProcessMode = ProcessModeEnum.Always };
        _musicB = new AudioStreamPlayer { Bus = "Music", ProcessMode = ProcessModeEnum.Always };
        _musicA.VolumeDb = -60f;
        _musicB.VolumeDb = -60f;
        AddChild(_musicA);
        AddChild(_musicB);
    }

    public override void _Notification(int what)
    {
        // Release stream/playback references before Godot's final ResourceDB cleanup,
        // otherwise active BGM reports leaked AudioStreamWAV / AudioStreamPlaybackWAV on exit.
        if (what != NotificationExitTree && what != NotificationPredelete) return;
        Shutdown();
    }

    /// <summary>Stops all playback and drops stream references (used before quitting and on exit).</summary>
    public void Shutdown()
    {
        if (_musicA != null) { _musicA.Stop(); _musicA.Stream = null; }
        if (_musicB != null) { _musicB.Stop(); _musicB.Stream = null; }
        foreach (var p in _pool) { p.Stop(); p.Stream = null; }
        _sfx.Clear();
        _curMusic = "";
    }

    private static void EnsureBus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0) return;
        int idx = AudioServer.BusCount;
        AudioServer.AddBus(idx);
        AudioServer.SetBusName(idx, name);
    }

    /// <summary>Sets a bus volume from a linear 0..1 slider value (0 mutes the bus).</summary>
    public void SetBusLinear(string name, float linear)
    {
        int idx = AudioServer.GetBusIndex(name);
        if (idx < 0) return;
        linear = Mathf.Clamp(linear, 0f, 1f);
        AudioServer.SetBusMute(idx, linear <= 0.001f);
        AudioServer.SetBusVolumeDb(idx, Mathf.LinearToDb(Mathf.Max(0.0001f, linear)));
    }

    public AudioStream GetSfx(string name)
    {
        if (_sfx.TryGetValue(name, out var s)) return s;
        s = GD.Load<AudioStream>($"res://audio/sfx/{name}.wav");
        if (s == null) GD.PrintErr("Missing sfx: " + name);
        _sfx[name] = s;
        return s;
    }

    public void PlaySfx(string name, float volumeDb = 0f, float pitchVar = 0.06f)
    {
        if (string.IsNullOrEmpty(name)) return;
        var stream = GetSfx(name);
        if (stream == null) return;
        var p = _pool[_poolIdx];
        _poolIdx = (_poolIdx + 1) % PoolSize;
        p.Stream = stream;
        p.VolumeDb = volumeDb;
        p.PitchScale = 1f + (GD.Randf() * 2f - 1f) * pitchVar;
        p.Play();
    }

    public void PlayMusic(string name, float fadeSeconds = 1.0f)
    {
        if (_curMusic == name) return;
        _curMusic = name ?? "";
        _fadeSpeed = 1f / Math.Max(0.05f, fadeSeconds);
        if (string.IsNullOrEmpty(name))
        {
            _musicTargetDb = -60f;
            return;
        }
        var stream = GD.Load<AudioStream>($"res://audio/{name}.wav");
        if (stream == null)
        {
            GD.PrintErr("Missing music: " + name);
            return;
        }
        if (stream is AudioStreamWav wav)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = (int)(wav.GetLength() * wav.MixRate);
        }
        _aActive = !_aActive;
        var next = _aActive ? _musicA : _musicB;
        next.Stream = stream;
        next.VolumeDb = -50f;
        next.Play();
        _musicTargetDb = -7f;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var active = _aActive ? _musicA : _musicB;
        var inactive = _aActive ? _musicB : _musicA;
        float step = 55f * dt * _fadeSpeed;
        if (_musicTargetDb > -30f)
        {
            if (active.VolumeDb < _musicTargetDb) active.VolumeDb = Math.Min(_musicTargetDb, active.VolumeDb + step);
        }
        if (inactive.Playing)
        {
            inactive.VolumeDb = Math.Max(-60f, inactive.VolumeDb - step);
            if (inactive.VolumeDb <= -59f) inactive.Stop();
        }
        if (_musicTargetDb <= -30f && active.Playing)
        {
            active.VolumeDb = Math.Max(-60f, active.VolumeDb - step);
            if (active.VolumeDb <= -59f) active.Stop();
        }
    }
}
