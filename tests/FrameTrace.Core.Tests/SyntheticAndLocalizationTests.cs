using FrameTrace.Domain;

namespace FrameTrace.Core.Tests;

public class SyntheticAndLocalizationTests
{
    [Theory]
    [InlineData(SyntheticScenario.Healthy, 100, 140)]
    [InlineData(SyntheticScenario.CpuBoundStutter, 60, 110)]
    [InlineData(SyntheticScenario.GpuBoundSmooth, 45, 75)]
    [InlineData(SyntheticScenario.ThermalThrottling, 60, 110)]
    [InlineData(SyntheticScenario.MemoryPressure, 50, 100)]
    public void SyntheticScenarios_ProducePlausibleCaptures(SyntheticScenario scenario, double minFps, double maxFps)
    {
        var capture = SyntheticCaptureGenerator.Generate(scenario, 60, seed: 42);

        Assert.True(capture.Frames.Count > 1000);
        Assert.NotEmpty(capture.Telemetry);
        Assert.Equal("SyntheticDemo.exe", capture.ProcessName);

        var stats = FrameTimeAnalyzer.Analyze(capture.Frames);
        Assert.InRange(stats.AverageFps, minFps, maxFps);
        Assert.True(stats.MedianFrameTimeMs > 0);
    }

    [Fact]
    public void SyntheticGeneration_IsDeterministicForSameSeed()
    {
        var a = SyntheticCaptureGenerator.Generate(SyntheticScenario.CpuBoundStutter, 30, seed: 7);
        var b = SyntheticCaptureGenerator.Generate(SyntheticScenario.CpuBoundStutter, 30, seed: 7);

        Assert.Equal(a.Frames.Count, b.Frames.Count);
        for (int i = 0; i < a.Frames.Count; i += 50)
        {
            Assert.Equal(a.Frames[i].FrameTimeMs, b.Frames[i].FrameTimeMs, 6);
            Assert.Equal(a.Frames[i].TimeSeconds, b.Frames[i].TimeSeconds, 6);
        }
    }

    [Fact]
    public void SyntheticCpuScenario_ContainsStutterEvents()
    {
        var capture = SyntheticCaptureGenerator.Generate(SyntheticScenario.CpuBoundStutter, 60, seed: 1234);
        var events = StutterDetector.Detect(capture.Frames, telemetry: capture.Telemetry, captureStart: capture.StartedAt);
        Assert.True(events.Count >= 3);
    }

    [Fact]
    public void SyntheticHealthyScenario_HasNoStutterEvents()
    {
        var capture = SyntheticCaptureGenerator.Generate(SyntheticScenario.Healthy, 60, seed: 1234);
        var events = StutterDetector.Detect(capture.Frames, telemetry: capture.Telemetry, captureStart: capture.StartedAt);
        Assert.Empty(events);
    }

    [Fact]
    public void SessionBuilder_BuildsCompleteSession()
    {
        var capture = SyntheticCaptureGenerator.Generate(SyntheticScenario.ThermalThrottling, 45, seed: 99);
        var session = SessionBuilder.Build(new SessionBuildRequest
        {
            Name = "Thermal test",
            GameName = capture.GameName,
            ProcessName = capture.ProcessName,
            StartedAt = capture.StartedAt,
            EndedAt = capture.StartedAt.AddSeconds(45),
            Mode = CaptureMode.Synthetic,
            IsSynthetic = true,
            Frames = capture.Frames,
            Telemetry = capture.Telemetry,
            Hardware = new HardwareInfo { CpuName = "Test CPU", GpuName = "Test GPU" },
        });

        Assert.Equal("Thermal test", session.Name);
        Assert.True(session.IsSynthetic);
        Assert.Equal(CaptureMode.Synthetic, session.Mode);
        Assert.True(session.FrameStats.FrameCount > 1000);
        Assert.NotEmpty(session.FrameSeries);
        Assert.NotEmpty(session.HistogramCounts);
        Assert.True(session.HistogramBucketMs > 0);
        Assert.NotEmpty(session.Report.Findings);
        Assert.Contains(TextKeys.LimSynthetic, session.Report.Limitations);
        Assert.Contains(TextKeys.LimSyntheticNeverReal, session.Report.Limitations);
        Assert.Equal(session.StutterEvents.Count, session.FrameStats.StutterEventCount);
    }

    [Fact]
    public void SessionBuilder_DefaultNameIsGeneratedWhenEmpty()
    {
        var capture = SyntheticCaptureGenerator.Generate(SyntheticScenario.Healthy, 20, seed: 5);
        var session = SessionBuilder.Build(new SessionBuildRequest
        {
            GameName = "Demo Game",
            StartedAt = capture.StartedAt,
            EndedAt = capture.StartedAt.AddSeconds(20),
            Frames = capture.Frames,
            Telemetry = capture.Telemetry,
            IsSynthetic = true,
        });

        Assert.False(string.IsNullOrWhiteSpace(session.Name));
        Assert.Contains("Demo Game", session.Name);
    }

    [Fact]
    public void Localizer_ReturnsDistinctPersianAndEnglishTexts()
    {
        string fa = Localizer.T(TextKeys.FindingStutterTitle, Language.Persian);
        string en = Localizer.T(TextKeys.FindingStutterTitle, Language.English);

        Assert.False(string.IsNullOrWhiteSpace(fa));
        Assert.False(string.IsNullOrWhiteSpace(en));
        Assert.NotEqual(fa, en);
        Assert.NotEqual(TextKeys.FindingStutterTitle, fa);
        Assert.NotEqual(TextKeys.FindingStutterTitle, en);
    }

    [Fact]
    public void Localizer_FormatsArgumentsInBothLanguages()
    {
        var args = new Dictionary<string, object?>
        {
            ["count"] = "10",
            ["duration"] = "60",
            ["freq"] = "10",
            ["peak"] = "41.5",
            ["baseline"] = "11.1",
        };
        string fa = Localizer.Format(TextKeys.FindingStutterDesc, args, Language.Persian);
        string en = Localizer.Format(TextKeys.FindingStutterDesc, args, Language.English);

        Assert.DoesNotContain("{", en);
        Assert.DoesNotContain("{", fa);
        Assert.Contains("10", en);
        Assert.Contains("60", en);
        Assert.Contains("41.5", en);
        Assert.Contains("41.5", fa);
    }

    [Fact]
    public void Localizer_EnumHelpersReturnLocalizedStrings()
    {
        foreach (var lang in new[] { Language.Persian, Language.English })
        {
            foreach (ConfidenceLevel level in Enum.GetValues<ConfidenceLevel>())
                Assert.NotEqual("", Localizer.Confidence(level, lang));
            foreach (Severity s in Enum.GetValues<Severity>())
                Assert.NotEqual("", Localizer.Severity(s, lang));
            foreach (FindingCategory c in Enum.GetValues<FindingCategory>())
                Assert.NotEqual("", Localizer.Category(c, lang));
            foreach (SystemStatus st in Enum.GetValues<SystemStatus>())
                Assert.NotEqual("", Localizer.Status(st, lang));
            foreach (StutterKind k in Enum.GetValues<StutterKind>())
                Assert.NotEqual("", Localizer.StutterKind(k, lang));
        }
    }

    [Fact]
    public void Fmt_FormatsNumbersInvariantly()
    {
        Assert.Equal("12.5", Fmt.Num(12.5));
        Assert.Equal("—", Fmt.Num(null));
        Assert.Equal("50%", Fmt.Pct(50));
        Assert.Equal("—", Fmt.Pct(null));
        Assert.Equal("42", Fmt.Int(42));
    }
}
