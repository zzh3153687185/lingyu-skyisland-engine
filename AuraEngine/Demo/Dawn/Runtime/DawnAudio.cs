using AuraEngine.Development;
using AuraEngine.Profile;
using Microsoft.Xna.Framework.Audio;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>
/// Per-Dawn-session sound owner. Construct, update and dispose on the game thread.
/// Construction is silent and does not initialize the audio backend. Call Update
/// once per frame and Play only after a real event succeeds, never from Draw.
/// </summary>
public sealed class DawnAudio : IDisposable
{
    internal const int MaxVoices = 4;
    internal const float EffectGain = .22f;
    internal const float AmbienceGain = .12f;
    private sealed record Voice(SoundEffectInstance Instance);
    private readonly Dictionary<DawnAudioCue, SoundEffect> _effects = new();
    private readonly Dictionary<DawnAudioCue, double> _nextPlay = new();
    private readonly List<Voice> _voices = new(MaxVoices);
    private SoundEffect? _ambienceEffect;
    private SoundEffectInstance? _ambience;
    private bool _initialized, _unavailable, _paused, _disposed, _muted;
    private bool _playLimitReported;
    private double _clock, _ambienceRetryAt;
    private float _volume = 1, _ambienceFade;

    /// <summary>False after a known backend failure; true does not certify untested hardware.</summary>
    public bool IsAvailable => !_unavailable && !_disposed;
    public bool IsInitialized => _initialized;
    public bool IsPaused => _paused;
    public string? FailureReason { get; private set; }

    /// <summary>Local gain, 0..1, multiplied by existing global master/category settings.</summary>
    public float Volume
    {
        get => _volume;
        set { ValidateGain(value); _volume = value; RefreshVolumes(); }
    }

    /// <summary>Muting clears short voices and restarts the ambience fade on unmute.</summary>
    public bool Muted
    {
        get => _muted;
        set
        {
            if (_muted == value) return;
            _muted = value;
            if (value) { ClearVoices(); _ambience?.Stop(); }
            _ambienceFade = 0;
            RefreshVolumes();
        }
    }

    public void Update(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (_disposed || _paused) return;
        _clock += seconds;
        ReapStoppedVoices();
        if (_muted || _volume == 0 || CategoryVolume(ambient: true) == 0) { RefreshVolumes(); return; }
        if (!EnsureInitialized()) return;
        _ambienceFade = Math.Min(1, _ambienceFade + (float)Math.Min(seconds, .25) / .8f);
        RefreshVolumes();
        if (_ambience is { State: SoundState.Stopped } && _clock >= _ambienceRetryAt)
        {
            try { _ambience.Play(); }
            catch (InstancePlayLimitException ex) { _ambienceRetryAt = _clock + .5; ReportPlayLimit(ex); }
            catch (NoAudioHardwareException ex) { DisableUnavailable(ex); }
        }
    }

    /// <returns>False for paused/muted/unavailable/cooldown/full-voice conditions.</returns>
    public bool Play(DawnAudioCue cue)
    {
        if (!Enum.IsDefined(cue)) throw new ArgumentOutOfRangeException(nameof(cue));
        if (_disposed || _paused || _muted || _volume == 0 || CategoryVolume(ambient: false) == 0) return false;
        if (_nextPlay.TryGetValue(cue, out double next) && _clock < next) return false;
        if (!EnsureInitialized()) return false;
        ReapStoppedVoices();
        // Death and crossing have narrative priority over four overlapping taps.
        if (cue is DawnAudioCue.Death or DawnAudioCue.Portal) ClearVoices();
        if (_voices.Count >= MaxVoices) return false;
        SoundEffectInstance? instance = null;
        try
        {
            instance = _effects[cue].CreateInstance();
            instance.Volume = EffectGain * _volume * CategoryVolume(ambient: false);
            instance.Play();
            _voices.Add(new Voice(instance));
            _nextPlay[cue] = _clock + Cooldown(cue);
            return true;
        }
        catch (InstancePlayLimitException ex)
        { instance?.Dispose(); _nextPlay[cue] = _clock + Cooldown(cue); ReportPlayLimit(ex); return false; }
        catch (NoAudioHardwareException ex) { instance?.Dispose(); DisableUnavailable(ex); return false; }
    }

    public void Pause()
    {
        if (_disposed || _paused) return;
        _paused = true;
        if (_ambience is { State: SoundState.Playing }) _ambience.Pause();
        foreach (var voice in _voices)
            if (voice.Instance.State == SoundState.Playing) voice.Instance.Pause();
    }

    public void Resume()
    {
        if (_disposed || !_paused) return;
        _paused = false;
        if (_muted) return;
        try
        {
            if (_ambience is { State: SoundState.Paused }) _ambience.Resume();
            foreach (var voice in _voices)
                if (voice.Instance.State == SoundState.Paused) voice.Instance.Resume();
        }
        catch (InstancePlayLimitException ex)
        {
            ReportPlayLimit(ex); ClearVoices(); _ambience?.Stop();
            _ambienceFade = 0; _ambienceRetryAt = _clock + .5;
        }
        catch (NoAudioHardwareException ex) { DisableUnavailable(ex); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleaseResources();
    }

    private bool EnsureInitialized()
    {
        if (_unavailable || _disposed) return false;
        if (_initialized) return true;
        try
        {
            foreach (DawnAudioCue cue in Enum.GetValues<DawnAudioCue>())
                _effects.Add(cue, new SoundEffect(DawnAudioSynthesis.CreateCue(cue), DawnAudioSynthesis.SampleRate, AudioChannels.Mono));
            _ambienceEffect = new SoundEffect(DawnAudioSynthesis.CreateAmbience(), DawnAudioSynthesis.SampleRate, AudioChannels.Mono);
            _ambience = _ambienceEffect.CreateInstance();
            _ambience.IsLooped = true;
            _ambience.Volume = 0;
            _initialized = true;
            return true;
        }
        catch (NoAudioHardwareException ex) { DisableUnavailable(ex); return false; }
        catch { ReleaseResources(); throw; } // Unexpected content/programming failures remain visible.
    }

    private void RefreshVolumes()
    {
        float gain = _muted ? 0 : _volume;
        if (_ambience is not null) _ambience.Volume = AmbienceGain * gain * CategoryVolume(ambient: true) * _ambienceFade;
        foreach (var voice in _voices) voice.Instance.Volume = EffectGain * gain * CategoryVolume(ambient: false);
    }

    private static float CategoryVolume(bool ambient)
    {
        var settings = GlobalSettings.Instance;
        if (settings is null) return 1;
        return Math.Clamp(settings.MasterVolumeIndex, 0, 4) * .25f
            * Math.Clamp(ambient ? settings.AmbientVolumeIndex : settings.SfxVolumeIndex, 0, 4) * .25f;
        // SoundEffect.MasterVolume may further attenuate; never change that shared static setting here.
    }

    private void ReapStoppedVoices()
    {
        for (int i = _voices.Count - 1; i >= 0; i--)
            if (_voices[i].Instance.State == SoundState.Stopped)
            { _voices[i].Instance.Dispose(); _voices.RemoveAt(i); }
    }

    private void ClearVoices()
    {
        foreach (var voice in _voices) { voice.Instance.Stop(); voice.Instance.Dispose(); }
        _voices.Clear();
    }

    private void ReleaseResources()
    {
        ClearVoices();
        _ambience?.Dispose(); _ambience = null;
        _ambienceEffect?.Dispose(); _ambienceEffect = null;
        foreach (var effect in _effects.Values) effect.Dispose();
        _effects.Clear(); _initialized = false;
    }

    private void DisableUnavailable(NoAudioHardwareException exception)
    {
        _unavailable = true;
        FailureReason = exception.GetType().Name + ": " + exception.Message;
        Trace.TraceWarning("Dawn audio disabled: {0}", FailureReason);
        DevelopmentRuntime.Log("dawn.audio.unavailable", FailureReason);
        ReleaseResources();
    }

    private void ReportPlayLimit(InstancePlayLimitException exception)
    {
        if (_playLimitReported) return;
        _playLimitReported = true;
        Trace.TraceWarning("Dawn audio voice limit: {0}", exception.Message);
        DevelopmentRuntime.Log("dawn.audio.voice_limit", exception.Message);
    }

    private static double Cooldown(DawnAudioCue cue) => cue switch
    {
        DawnAudioCue.Harvest => .18, DawnAudioCue.Attack => .15,
        DawnAudioCue.Hit => .20, DawnAudioCue.Device => .35,
        DawnAudioCue.Interact => .10, DawnAudioCue.Error => .30,
        _ => .45
    };

    private static void ValidateGain(float value)
    {
        if (!float.IsFinite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value));
    }
}
