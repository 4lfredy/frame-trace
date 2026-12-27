using FrameTrace.Domain;

namespace FrameTrace.Core.Tests;

public class DiagnosticEngineTests
{
    private static CaptureSession Build(SyntheticScenario scenario, double seconds = 60, bool isElevated = true, NetworkDiagnosticsResult? network = null)
    {
        var capture = SyntheticCaptureGenerator.Generate(scenario, seconds, seed: 1234 + (int)scenario);
        return SessionBuilder.Build(new SessionBuildRequest
        {
            Name = "Test " + scenario,
            GameName = capture.GameName,
            ProcessName = capture.ProcessName,
            StartedAt = capture.StartedAt,
            EndedAt = capture.StartedAt.AddSeconds(seconds),
            Mode = CaptureMode.Synthetic,
            IsSynthetic = true,
            Frames = capture.Frames,
            Telemetry = capture.Telemetry,
            Hardware = new HardwareInfo { CpuName = "Test CPU", GpuName = "Test GPU", CpuPhysicalCores = 8, CpuLogicalProcessors = 16 },
            Network = network,
            IsElevated = isElevated,
        });
    }

    [Fact]
    public void HealthyCapture_IsNormalWithNoAnomalyFinding()
    {
        var session = Build(SyntheticScenario.Healthy);
        var report = session.Report;

        Assert.Equal(SystemStatus.Normal, report.Status);
        Assert.Equal(TextKeys.StatusNormal, report.StatusKey);
        Assert.Contains(report.Findings, f => f.Id == "frame.no_anomaly");
        Assert.DoesNotContain(report.Findings, f => f.Severity >= Severity.High);
        Assert.NotEmpty(report.Recommendations);
        Assert.Contains(TextKeys.LimSynthetic, report.Limitations);
        Assert.Contains(TextKeys.LimSyntheticNeverReal, report.Limitations);
        Assert.Contains(TextKeys.LimNoNetwork, report.Limitations);
    }

    [Fact]
    public void CpuBoundStutter_IsPerformanceInstabilityWithEvidence()
    {
        var session = Build(SyntheticScenario.CpuBoundStutter);
        var report = session.Report;

        Assert.Equal(SystemStatus.PerformanceInstability, report.Status);
        var stutter = report.Findings.First(f => f.Id == "frame.stutter");
        Assert.Equal(FindingCategory.FramePacing, stutter.Category);
        Assert.True(stutter.Severity >= Severity.High);
        Assert.Equal(ConfidenceLevel.ConfirmedObservation, stutter.Confidence);
        Assert.NotEmpty(stutter.SupportingEvidence);
        Assert.NotEmpty(stutter.MissingMeasurements);
        Assert.False(string.IsNullOrWhiteSpace(stutter.RecommendedActionKey));
        Assert.False(string.IsNullOrWhiteSpace(stutter.NextTestKey));
        Assert.False(string.IsNullOrWhiteSpace(stutter.VerificationKey));

        var cpu = report.Findings.First(f => f.Id == "cpu.limitation");
        Assert.Equal(FindingCategory.Cpu, cpu.Category);
        Assert.True(cpu.Confidence is ConfidenceLevel.HighConfidence or ConfidenceLevel.ModerateHypothesis);
        Assert.NotEmpty(cpu.SupportingEvidence);
        Assert.NotEmpty(cpu.MissingMeasurements);
        Assert.NotEmpty(report.Recommendations);
    }

    [Fact]
    public void ThermalThrottling_ProducesThermalFinding()
    {
        var session = Build(SyntheticScenario.ThermalThrottling);
        var report = session.Report;

        Assert.Contains(report.Findings, f => f.Id == "cpu.thermal");
        var thermal = report.Findings.First(f => f.Id == "cpu.thermal");
        Assert.Equal(FindingCategory.Thermal, thermal.Category);
        Assert.True(thermal.Confidence is ConfidenceLevel.ModerateHypothesis or ConfidenceLevel.HighConfidence);
        Assert.NotEmpty(thermal.SupportingEvidence);
        Assert.True(report.Status is SystemStatus.PerformanceInstability or SystemStatus.PotentialIssue);
    }

    [Fact]
    public void MemoryPressure_ProducesMemoryFinding()
    {
        var session = Build(SyntheticScenario.MemoryPressure);
        var report = session.Report;

        var mem = report.Findings.FirstOrDefault(f => f.Id == "memory.pressure");
        Assert.NotNull(mem);
        Assert.Equal(FindingCategory.Memory, mem!.Category);
        Assert.NotEmpty(mem.SupportingEvidence);
    }

    [Fact]
    public void GpuBoundSmooth_IsNormalWithGpuBoundInfo()
    {
        var session = Build(SyntheticScenario.GpuBoundSmooth);
        var report = session.Report;

        Assert.Equal(SystemStatus.Normal, report.Status);
        Assert.Contains(report.Findings, f => f.Id == "gpu.bound");
        Assert.DoesNotContain(report.Findings, f => f.Id == "frame.stutter");
    }

    [Fact]
    public void EmptyFrames_ProduceInsufficientData()
    {
        var report = DiagnosticEngine.Diagnose(new DiagnosticInput
        {
            FrameStats = new FrameTimeStats(),
            IsSynthetic = false,
            IsElevated = true,
        });

        Assert.Equal(SystemStatus.InsufficientData, report.Status);
        Assert.Contains(report.Findings, f => f.Id == "data.empty");
        Assert.Equal(ConfidenceLevel.InsufficientEvidence, report.Findings.First(f => f.Id == "data.empty").Confidence);
    }

    [Fact]
    public void ShortCapture_IsFlaggedAndLimitationAdded()
    {
        var capture = SyntheticCaptureGenerator.Generate(SyntheticScenario.Healthy, 4, seed: 11);
        var session = SessionBuilder.Build(new SessionBuildRequest
        {
            Name = "Short",
            StartedAt = capture.StartedAt,
            EndedAt = capture.StartedAt.AddSeconds(4),
            Frames = capture.Frames,
            Telemetry = capture.Telemetry,
            IsSynthetic = true,
        });

        Assert.Contains(session.Report.Findings, f => f.Id == "data.short_capture");
        Assert.Contains(TextKeys.LimShortCapture, session.Report.Limitations);
        Assert.NotEqual(SystemStatus.Normal, session.Report.Status);
    }

    [Fact]
    public void NoTelemetry_DoesNotClaimCpuLimitationWithHighConfidence()
    {
        var capture = SyntheticCaptureGenerator.Generate(SyntheticScenario.CpuBoundStutter, 60, seed: 77);
        var session = SessionBuilder.Build(new SessionBuildRequest
        {
            Name = "No telemetry",
            StartedAt = capture.StartedAt,
            EndedAt = capture.StartedAt.AddSeconds(60),
            Frames = capture.Frames,
            Telemetry = Array.Empty<TelemetrySample>(),
            IsSynthetic = true,
        });

        var cpu = session.Report.Findings.FirstOrDefault(f => f.Id == "cpu.limitation");
        if (cpu != null)
        {
            Assert.NotEqual(ConfidenceLevel.ConfirmedObservation, cpu.Confidence);
            Assert.NotEqual(ConfidenceLevel.HighConfidence, cpu.Confidence);
            Assert.NotEmpty(cpu.MissingMeasurements);
        }
        Assert.DoesNotContain(session.Report.Findings, f => f.Id == "cpu.limitation" && f.Confidence is ConfidenceLevel.ConfirmedObservation or ConfidenceLevel.HighConfidence);
    }

    [Fact]
    public void NotElevated_AddsNoAdminLimitation()
    {
        var session = Build(SyntheticScenario.Healthy, isElevated: false);
        Assert.Contains(TextKeys.LimNoAdmin, session.Report.Limitations);
    }

    [Fact]
    public void NetworkInstability_IsDetectedFromDiagnosticsResult()
    {
        var network = new NetworkDiagnosticsResult
        {
            Endpoint = "1.1.1.1",
            Method = "ICMP",
            Sent = 20,
            Received = 18,
            LossPercent = 10,
            MinRttMs = 20,
            AvgRttMs = 45,
            MaxRttMs = 120,
            JitterMs = 40,
        };
        var session = Build(SyntheticScenario.Healthy, network: network);

        var finding = session.Report.Findings.FirstOrDefault(f => f.Id == "network.instability");
        Assert.NotNull(finding);
        Assert.Equal(FindingCategory.Network, finding!.Category);
        Assert.Equal(ConfidenceLevel.ConfirmedObservation, finding.Confidence);
        Assert.Contains(TextKeys.LimIcmp, session.Report.Limitations);
        Assert.DoesNotContain(TextKeys.LimNoNetwork, session.Report.Limitations);
    }

    [Fact]
    public void StableNetwork_DoesNotProduceNetworkFinding()
    {
        var network = new NetworkDiagnosticsResult
        {
            Endpoint = "1.1.1.1",
            Sent = 20,
            Received = 20,
            LossPercent = 0,
            AvgRttMs = 12,
            MaxRttMs = 18,
            JitterMs = 2,
        };
        var session = Build(SyntheticScenario.Healthy, network: network);
        Assert.DoesNotContain(session.Report.Findings, f => f.Id == "network.instability");
    }

    [Fact]
    public void Diagnosis_IsDeterministic()
    {
        var capture = SyntheticCaptureGenerator.Generate(SyntheticScenario.ThermalThrottling, 60, seed: 555);
        var input = new DiagnosticInput
        {
            FrameStats = FrameTimeAnalyzer.Analyze(capture.Frames),
            Frames = capture.Frames,
            Stutters = StutterDetector.Detect(capture.Frames, telemetry: capture.Telemetry, captureStart: capture.StartedAt),
            Telemetry = capture.Telemetry,
            TelemetrySummary = TelemetryAggregator.Summarize(capture.Telemetry),
            CaptureStart = capture.StartedAt,
            IsSynthetic = true,
            IsElevated = true,
        };

        var a = DiagnosticEngine.Diagnose(input);
        var b = DiagnosticEngine.Diagnose(input);

        Assert.Equal(a.Status, b.Status);
        Assert.Equal(a.Findings.Select(f => f.Id), b.Findings.Select(f => f.Id));
        Assert.Equal(a.Findings.Select(f => f.Confidence), b.Findings.Select(f => f.Confidence));
        Assert.Equal(a.Recommendations.Select(r => r.Id), b.Recommendations.Select(r => r.Id));
    }

    [Fact]
    public void Findings_AreOrderedBySeverityDescending()
    {
        var report = Build(SyntheticScenario.ThermalThrottling).Report;
        for (int i = 1; i < report.Findings.Count; i++)
            Assert.True(report.Findings[i - 1].Severity >= report.Findings[i].Severity);
    }

    [Fact]
    public void Recommendations_AreUniqueAndHaveAllFields()
    {
        var report = Build(SyntheticScenario.CpuBoundStutter).Report;
        Assert.Equal(report.Recommendations.Select(r => r.Id).Distinct().Count(), report.Recommendations.Count);
        Assert.All(report.Recommendations, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.TitleKey));
            Assert.False(string.IsNullOrWhiteSpace(r.WhyKey));
            Assert.False(string.IsNullOrWhiteSpace(r.CheckKey));
            Assert.False(string.IsNullOrWhiteSpace(r.ConfirmationKey));
        });
    }

    [Fact]
    public void ReportSummary_IsLocalizedInBothLanguages()
    {
        var report = Build(SyntheticScenario.CpuBoundStutter).Report;
        string fa = Localizer.Format(report.SummaryKey, report.SummaryArgs, Language.Persian);
        string en = Localizer.Format(report.SummaryKey, report.SummaryArgs, Language.English);

        Assert.False(string.IsNullOrWhiteSpace(fa));
        Assert.False(string.IsNullOrWhiteSpace(en));
        Assert.DoesNotContain("{", en);
        Assert.DoesNotContain("{", fa);
    }
}
