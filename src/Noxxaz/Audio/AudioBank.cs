using System.Text.Json;
using Microsoft.Xna.Framework.Audio;
using Noxxaz.Core;
using NVorbis;

namespace Noxxaz.Audio;

/// <summary>Owns every sound: effects, looping music and the one-at-a-time radio voice.</summary>
public sealed class AudioBank : IDisposable
{
    private readonly string _root;
    private readonly Dictionary<string, SoundEffect> _sounds = [];
    private readonly Queue<(string Name, string Speaker, string Text)> _radio = new();
    private readonly Dictionary<string, float> _cooldowns = [];
    private readonly Dictionary<string, Line[]> _callouts;
    private readonly Dictionary<string, int> _lastPick = [];
    private SoundEffectInstance? _music;
    private SoundEffectInstance? _voice;
    private SoundEffectInstance? _sample;
    private string? _track;
    private bool _muted;

    public AudioBank(string contentRoot)
    {
        _root = contentRoot;
        _callouts = JsonSerializer.Deserialize<Dictionary<string, Line[]>>(
            File.ReadAllText(Path.Combine(_root, "Callouts.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        foreach (var path in Directory.EnumerateFiles(Path.Combine(_root, "Audio"), "*.wav"))
            _sounds[Path.GetFileNameWithoutExtension(path)] = LoadWave(path);
        foreach (var path in Directory.EnumerateFiles(Path.Combine(_root, "Voice"), "*.wav"))
            _sounds["voice/" + Path.GetFileNameWithoutExtension(path)] = LoadWave(path);
        foreach (var path in Directory.EnumerateFiles(Path.Combine(_root, "Audio"), "*.ogg"))
            _sounds["music/" + Path.GetFileNameWithoutExtension(path)] = LoadVorbis(path);
    }

    /// <summary>Subtitle of the line being spoken, if any.</summary>
    public (string Speaker, string Text)? Speaking { get; private set; }

    /// <summary>Volumes from 0 to 1, each scaling the game's own mix.</summary>
    public float MusicVolume { get; set; } = 1;
    public float EffectsVolume { get; set; } = 1;
    public float VoiceVolume { get; set; } = 1;

    public bool Muted
    {
        get => _muted;
        set { _muted = value; SoundEffect.MasterVolume = value ? 0 : 1; }
    }

    public void Play(string name, float volume = 1, float pan = 0, float pitch = 0) =>
        _sounds[name].Play(volume * EffectsVolume, pitch, Math.Clamp(pan, -1, 1));

    /// <summary>Plays a radio line at the voice volume, cutting off the last sample, so the level can be judged.</summary>
    public void SampleVoice()
    {
        _sample?.Dispose();
        _sample = _sounds["voice/start"].CreateInstance();
        _sample.Volume = VoiceVolume;
        _sample.Play();
    }

    private void Squelch() => _sounds["squelch"].Play(0.5f * VoiceVolume, 0, 0);

    public void Music(string name)
    {
        if (_track == name) return;
        _track = name;
        _music?.Dispose();
        _music = _sounds["music/" + name].CreateInstance();
        _music.IsLooped = true;
        _music.Volume = 0.6f * MusicVolume;
        _music.Play();
    }

    /// <summary>Queues a radio line, ignoring one that was requested too recently.</summary>
    public void Say(string clip, string speaker, string text, float cooldown = 6)
    {
        if (_cooldowns.GetValueOrDefault(clip) > 0 || _radio.Count >= 2) return;
        _cooldowns[clip] = cooldown;
        _radio.Enqueue((clip, speaker, text));
    }

    /// <summary>Queues one of a category's radio lines, never the same one twice running.</summary>
    /// <param name="chatter">Said only if the channel is free, so that it cannot delay a warning.</param>
    public void Call(string category, float cooldown = 6, bool chatter = false)
    {
        if (_cooldowns.GetValueOrDefault(category) > 0 || _radio.Count >= 2) return;
        if (chatter && (_voice is not null || _radio.Count > 0)) return;

        var lines = _callouts[category];
        var last = _lastPick.GetValueOrDefault(category, -1);
        var pick = Random.Shared.Next(last < 0 || lines.Length == 1 ? lines.Length : lines.Length - 1);
        if (last >= 0 && lines.Length > 1 && pick >= last) pick++;
        _lastPick[category] = pick;
        _cooldowns[category] = cooldown;
        _radio.Enqueue((pick == 0 ? category : $"{category}_{pick + 1}", lines[pick].Speaker, lines[pick].Text));
    }

    public void Silence()
    {
        _radio.Clear();
        _voice?.Dispose();
        _voice = null;
        _sample?.Dispose();
        _sample = null;
        Speaking = null;
    }

    public void Pause(bool paused)
    {
        if (paused) { _music?.Pause(); _voice?.Pause(); }
        else { _music?.Resume(); _voice?.Resume(); }
    }

    /// <summary>Lets the music be heard while its volume is set from the pause menu.</summary>
    public void PauseMusic(bool paused)
    {
        if (paused) _music?.Pause();
        else _music?.Resume();
    }

    public void Update(float dt)
    {
        foreach (var key in _cooldowns.Keys.ToArray()) _cooldowns[key] -= dt;

        if (_voice is { State: SoundState.Stopped })
        {
            _voice.Dispose();
            _voice = null;
            Speaking = null;
            Squelch();
        }

        if (_voice is null && _radio.TryDequeue(out var line))
        {
            Squelch();
            _voice = _sounds["voice/" + line.Name].CreateInstance();
            _voice.Volume = VoiceVolume;
            _voice.Play();
            Speaking = (line.Speaker, line.Text);
        }

        if (_voice is not null) _voice.Volume = VoiceVolume;

        if (_music is not null)
        {
            var target = (_voice is null || VoiceVolume == 0 ? 0.6f : 0.28f) * MusicVolume;
            _music.Volume += (target - _music.Volume) * Math.Min(1, dt * 8);
        }
    }

    public void Dispose()
    {
        _music?.Dispose();
        _voice?.Dispose();
        _sample?.Dispose();
        foreach (var sound in _sounds.Values) sound.Dispose();
    }

    private static SoundEffect LoadWave(string path)
    {
        using var stream = File.OpenRead(path);
        return SoundEffect.FromStream(stream);
    }

    private static SoundEffect LoadVorbis(string path)
    {
        using var reader = new VorbisReader(path);
        var samples = new float[reader.TotalSamples * reader.Channels];
        var read = 0;
        while (read < samples.Length)
        {
            var n = reader.ReadSamples(samples, read, samples.Length - read);
            if (n == 0) break;
            read += n;
        }

        var pcm = new byte[read * 2];
        for (var i = 0; i < read; i++)
        {
            var value = (short)(Math.Clamp(samples[i], -1, 1) * short.MaxValue);
            pcm[2 * i] = (byte)value;
            pcm[2 * i + 1] = (byte)(value >> 8);
        }
        return new SoundEffect(pcm, reader.SampleRate, (AudioChannels)reader.Channels);
    }
}
