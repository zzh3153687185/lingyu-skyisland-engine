using AuraEngine.Demo.Dawn.Runtime;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnAudioSynthesisTests
{
    private static double[] Samples(byte[] pcm)
    {
        Assert.AreEqual(0, pcm.Length % 2);
        var samples = new double[pcm.Length / 2];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = (short)(pcm[i * 2] | pcm[i * 2 + 1] << 8) / (double)short.MaxValue;
        return samples;
    }

    [TestMethod]
    public void EveryCueHasSilentEdgesAndBoundedNonSilentPcmWithoutAnAudioDevice()
    {
        foreach (DawnAudioCue cue in Enum.GetValues<DawnAudioCue>())
        {
            var samples = Samples(DawnAudioSynthesis.CreateCue(cue));
            Assert.IsTrue(samples.Length >= DawnAudioSynthesis.SampleRate / 10, cue.ToString());
            Assert.IsTrue(samples.Length < DawnAudioSynthesis.SampleRate * 2, cue.ToString());
            Assert.AreEqual(0d, samples[0], cue.ToString());
            Assert.AreEqual(0d, samples[^1], cue.ToString());
            double peak = samples.Max(Math.Abs);
            Assert.IsTrue(peak > .02 && peak <= .5001, $"{cue}: peak {peak}");
            double largestStep = samples.Zip(samples.Skip(1), (a,b) => Math.Abs(a-b)).Max();
            Assert.IsTrue(largestStep < .16, $"{cue}: discontinuity {largestStep}");
        }
    }

    [TestMethod]
    public void AmbienceIsPeriodicLowBiasAndHasNoExceptionalLoopJump()
    {
        var samples = Samples(DawnAudioSynthesis.CreateAmbience());
        Assert.AreEqual(DawnAudioSynthesis.SampleRate * 8, samples.Length);
        Assert.IsTrue(Math.Abs(samples.Average()) < .001, "A DC offset can click or bias a speaker.");
        double largestStep = samples.Zip(samples.Skip(1), (a,b) => Math.Abs(a-b)).Max();
        double seam = Math.Abs(samples[0]-samples[^1]);
        Assert.IsTrue(largestStep < .08, $"Step {largestStep}");
        Assert.IsTrue(seam <= largestStep + .0001, $"Loop jump {seam} exceeds the wave's own neighbouring samples.");
        Assert.IsTrue(samples.Max(Math.Abs) <= .5001);
    }

    [TestMethod]
    public void MaximumFourVoiceMixWithAmbientRetainsHeadroom()
    {
        double largestEffect = Enum.GetValues<DawnAudioCue>()
            .Max(cue => Samples(DawnAudioSynthesis.CreateCue(cue)).Max(Math.Abs));
        double ambient = Samples(DawnAudioSynthesis.CreateAmbience()).Max(Math.Abs);
        double conservativeSum = largestEffect * DawnAudio.MaxVoices * DawnAudio.EffectGain
            + ambient * DawnAudio.AmbienceGain;
        Assert.IsTrue(conservativeSum < .60, $"Worst-aligned Dawn-only peak {conservativeSum}");
    }

    [TestMethod]
    public void SynthesisIsReproducibleAndRejectsUnknownCue()
    {
        CollectionAssert.AreEqual(DawnAudioSynthesis.CreateCue(DawnAudioCue.Attack), DawnAudioSynthesis.CreateCue(DawnAudioCue.Attack));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => DawnAudioSynthesis.CreateCue((DawnAudioCue)999));
    }
}
