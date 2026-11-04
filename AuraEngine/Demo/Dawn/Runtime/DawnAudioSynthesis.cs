using System;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>Presentation events only; these never grant items or advance the simulation.</summary>
public enum DawnAudioCue
{
    Harvest, Attack, Hit, EnemyDefeated, Craft, Research, Device, Death,
    FlightTakeoff, FlightLand, Portal, Interact, Error
}

/// <summary>
/// Original, deterministic jade-bell / wood / air palette. Generates little-endian
/// signed 16-bit mono PCM without opening an audio device or loading external media.
/// </summary>
internal static class DawnAudioSynthesis
{
    public const int SampleRate = 22050;
    public const double PeakLimit = .5;

    public static byte[] CreateCue(DawnAudioCue cue)
    {
        double duration = cue switch
        {
            DawnAudioCue.Harvest => .22, DawnAudioCue.Attack => .24,
            DawnAudioCue.Hit => .28, DawnAudioCue.EnemyDefeated => .78,
            DawnAudioCue.Craft => .58, DawnAudioCue.Research => 1.15,
            DawnAudioCue.Device => .34, DawnAudioCue.Death => 1.25,
            DawnAudioCue.FlightTakeoff => .95, DawnAudioCue.FlightLand => .52,
            DawnAudioCue.Portal => 1.55, DawnAudioCue.Interact => .24,
            DawnAudioCue.Error => .30,
            _ => throw new ArgumentOutOfRangeException(nameof(cue))
        };
        int count = (int)Math.Ceiling(duration * SampleRate);
        var samples = new double[count];
        uint random = 0x9E3779B9u + (uint)cue;
        double filteredNoise = 0;
        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            random ^= random << 13; random ^= random >> 17; random ^= random << 5;
            filteredNoise += .12 * ((random / (double)uint.MaxValue * 2 - 1) - filteredNoise);
            double tap = Math.Sin(Math.Tau * 175 * t) * Math.Exp(-t * 26)
                + .32 * filteredNoise * Math.Exp(-t * 32);
            double air = filteredNoise * Math.Sin(Math.PI * t / duration);
            double sample = cue switch
            {
                DawnAudioCue.Harvest => .8 * tap + .25 * Bell(t, 880),
                DawnAudioCue.Attack => .7 * air + .2 * Chirp(t, 360, -700) * Math.Exp(-t * 14),
                DawnAudioCue.Hit => .8 * Chirp(t, 130, -180) * Math.Exp(-t * 16) + .35 * air,
                DawnAudioCue.EnemyDefeated => .5 * Bell(t, 440) + .45 * Bell(t - .10, 554.365) + .35 * Bell(t - .20, 659.255),
                DawnAudioCue.Craft => .5 * tap + .45 * Bell(t - .07, 659.255) + .3 * Bell(t - .16, 880),
                DawnAudioCue.Research => .35 * Bell(t, 440) + .4 * Bell(t - .13, 554.365) + .4 * Bell(t - .26, 659.255) + .35 * Bell(t - .39, 880),
                DawnAudioCue.Device => .6 * tap + .3 * Bell(t, 329.628),
                DawnAudioCue.Death => .36 * Bell(t, 369.994) + .3 * Bell(t - .22, 277.183) + .28 * Bell(t - .44, 220),
                DawnAudioCue.FlightTakeoff => .55 * air + .3 * Chirp(t, 220, 260) * Math.Sin(Math.PI * t / duration),
                DawnAudioCue.FlightLand => .35 * tap + .4 * Bell(t, 440) + .2 * Bell(t - .10, 659.255),
                DawnAudioCue.Portal => .2 * Bell(t, 220) + .32 * Bell(t - .12, 329.628) + .38 * Bell(t - .26, 440) + .3 * Bell(t - .40, 659.255) + .25 * air,
                DawnAudioCue.Interact => .4 * Bell(t, 659.255),
                DawnAudioCue.Error => .4 * Bell(t, 277.183) + .2 * Bell(t - .07, 246.942),
                _ => 0 // Validated by the duration switch before allocating samples.
            };
            // All cues enter and leave at zero. Delayed notes have their own attack.
            double envelope = Smooth(Math.Min(1, t / .012))
                * Smooth(Math.Min(1, (count - 1 - i) / (SampleRate * .045)));
            samples[i] = sample * envelope;
        }
        return Encode(samples);
    }

    public static byte[] CreateAmbience()
    {
        // Exact whole cycles over eight seconds make the buffer periodic. The
        // runtime fades its gain on entry instead of punching a gap into each loop.
        const int seconds = 8;
        var samples = new double[SampleRate * seconds];
        for (int i = 0; i < samples.Length; i++)
        {
            double phase = Math.Tau * i / samples.Length;
            double wind = 0;
            for (int partial = 0; partial < 24; partial++)
            {
                int cycles = 680 + partial * 53 + partial * partial * 3;
                wind += Math.Sin(phase * cycles + partial * 2.399963229728653) / (partial + 5);
            }
            double breath = .72 + .15 * Math.Sin(phase) + .08 * Math.Sin(phase * 3);
            samples[i] = .25 * wind * breath
                + .035 * Math.Sin(phase * 1318) + .024 * Math.Sin(phase * 1760);
        }
        return Encode(samples);
    }

    private static double Bell(double seconds, double frequency)
    {
        if (seconds <= 0) return 0;
        double attack = Smooth(Math.Min(1, seconds / .009));
        return attack * (Math.Sin(Math.Tau * frequency * seconds) * Math.Exp(-seconds * 7)
            + .22 * Math.Sin(Math.Tau * frequency * 2.01 * seconds) * Math.Exp(-seconds * 15));
    }

    private static double Chirp(double seconds, double startHz, double sweepHzPerSecond)
        => Math.Sin(Math.Tau * (startHz * seconds + .5 * sweepHzPerSecond * seconds * seconds));

    private static double Smooth(double value) => value * value * (3 - 2 * value);

    private static byte[] Encode(double[] samples)
    {
        double peak = 0;
        foreach (double value in samples)
        {
            if (!double.IsFinite(value)) throw new InvalidOperationException("Dawn PCM contains a non-finite sample.");
            peak = Math.Max(peak, Math.Abs(value));
        }
        // Attenuate peaks only; quiet details do not become full-scale noise.
        double gain = peak > PeakLimit ? PeakLimit / peak : 1;
        var pcm = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short value = (short)Math.Round(samples[i] * gain * short.MaxValue);
            pcm[i * 2] = (byte)(value & 255);
            pcm[i * 2 + 1] = (byte)((value >> 8) & 255);
        }
        return pcm;
    }
}
