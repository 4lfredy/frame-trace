using FrameTrace.Domain;

namespace FrameTrace.Core;

/// <summary>
/// Deterministic diagnostic engine. It correlates measured frame times, stutter events and telemetry and
/// emits findings with explicit confidence categories, supporting and contradicting evidence, missing
/// measurements, a next test and a verification method. It never claims a cause without evidence.
/// </summary>
public static class DiagnosticEngine
{
    public static DiagnosticReport Diagnose(DiagnosticInput input)
    {
        var stats = input.FrameStats;
        var sum = input.TelemetrySummary;
        var findings = new List<DiagnosticFinding>();
        var recommendations = new List<Recommendation>();
        var limitations = new List<string>();

        bool hasTelemetry = input.Telemetry.Count > 0;
        bool hasStutters = input.Stutters.Count > 0;
        bool shortCapture = stats.FrameCount < 300 || stats.DurationSeconds < 10.0;
        bool insufficient = stats.FrameCount < 100 || stats.DurationSeconds < 3.0;

        if (input.IsSynthetic)
        {
            limitations.Add(TextKeys.LimSynthetic);
            limitations.Add(TextKeys.LimSyntheticNeverReal);
        }
        else
        {
            limitations.Add(TextKeys.LimPresentMon);
        }
        if (!input.IsElevated) limitations.Add(TextKeys.LimNoAdmin);
        if (input.Network == null) limitations.Add(TextKeys.LimNoNetwork);
        else limitations.Add(TextKeys.LimIcmp);
        if (shortCapture) limitations.Add(TextKeys.LimShortCapture);

        if (stats.FrameCount == 0)
        {
            findings.Add(new DiagnosticFinding
            {
                Id = "data.empty",
                Category = FindingCategory.DataQuality,
                Severity = Severity.Medium,
                Confidence = ConfidenceLevel.InsufficientEvidence,
                TitleKey = TextKeys.FindingShortCaptureTitle,
                DescriptionKey = TextKeys.FindingShortCaptureDesc,
                SuspectedCauseKey = TextKeys.FindingShortCaptureTitle,
                Args = new() { ["frames"] = Fmt.Int(0), ["duration"] = Fmt.Num(0) },
                MissingMeasurements = { TextKeys.MissGpuBusy },
            });
            recommendations.Add(RecommendationCatalog.CaptureLonger());
            return BuildReport(SystemStatus.InsufficientData, findings, recommendations, limitations, stats, sum);
        }

        if (shortCapture)
        {
            findings.Add(new DiagnosticFinding
            {
                Id = "data.short_capture",
                Category = FindingCategory.DataQuality,
                Severity = insufficient ? Severity.Medium : Severity.Low,
                Confidence = ConfidenceLevel.ConfirmedObservation,
                TitleKey = TextKeys.FindingShortCaptureTitle,
                DescriptionKey = TextKeys.FindingShortCaptureDesc,
                SuspectedCauseKey = TextKeys.FindingShortCaptureTitle,
                Args = new() { ["frames"] = Fmt.Int(stats.FrameCount), ["duration"] = Fmt.Num(stats.DurationSeconds) },
                SupportingEvidence = { EvidenceItem.Of(TextKeys.EvFrameCount, ("value", Fmt.Int(stats.FrameCount))), EvidenceItem.Of(TextKeys.EvDuration, ("value", Fmt.Num(stats.DurationSeconds))) },
            });
            recommendations.Add(RecommendationCatalog.CaptureLonger());
        }

        if (insufficient)
        {
            return BuildReport(SystemStatus.InsufficientData, findings, recommendations, limitations, stats, sum);
        }

        // ---------------------------------------------------------------- frame pacing / stutter
        if (hasStutters)
        {
            var peakEvent = input.Stutters.OrderByDescending(e => e.PeakFrameTimeMs).First();
            double baseline = StutterDetector.Median(input.Stutters.Select(e => e.BaselineFrameTimeMs).ToList());
            bool hasFreeze = input.Stutters.Any(e => e.Kind == StutterKind.LongFreeze);
            bool hasDegradation = input.Stutters.Any(e => e.Kind == StutterKind.PerformanceDegradation);
            Severity sev = (stats.StutterFrequencyPerMinute >= 3.0 || hasFreeze || peakEvent.SeverityRatio >= 4.0 || hasDegradation)
                ? Severity.High
                : (stats.StutterFrequencyPerMinute >= 1.0 || peakEvent.SeverityRatio >= 2.5) ? Severity.Medium : Severity.Low;

            var f = new DiagnosticFinding
            {
                Id = "frame.stutter",
                Category = FindingCategory.FramePacing,
                Severity = sev,
                Confidence = ConfidenceLevel.ConfirmedObservation,
                TitleKey = TextKeys.FindingStutterTitle,
                DescriptionKey = TextKeys.FindingStutterDesc,
                SuspectedCauseKey = TextKeys.FindingStutterCause,
                RecommendedActionKey = TextKeys.FindingStutterAction,
                NextTestKey = TextKeys.FindingStutterNext,
                VerificationKey = TextKeys.FindingStutterVerify,
                StartTimeSeconds = input.Stutters.Min(e => e.StartTimeSeconds),
                EndTimeSeconds = input.Stutters.Max(e => e.StartTimeSeconds + e.DurationSeconds),
                Args = new()
                {
                    ["count"] = Fmt.Int(input.Stutters.Count),
                    ["duration"] = Fmt.Num(stats.DurationSeconds),
                    ["freq"] = Fmt.Num(stats.StutterFrequencyPerMinute),
                    ["peak"] = Fmt.Num(peakEvent.PeakFrameTimeMs),
                    ["baseline"] = Fmt.Num(baseline),
                },
                SupportingEvidence =
                {
                    EvidenceItem.Of(TextKeys.EvStutterCount, ("value", Fmt.Int(input.Stutters.Count)), ("freq", Fmt.Num(stats.StutterFrequencyPerMinute))),
                    EvidenceItem.Of(TextKeys.EvStutterPeak, ("value", Fmt.Num(peakEvent.PeakFrameTimeMs)), ("ratio", Fmt.Num(peakEvent.SeverityRatio))),
                    EvidenceItem.Of(TextKeys.EvP99, ("value", Fmt.Num(stats.P99FrameTimeMs))),
                    EvidenceItem.Of(TextKeys.EvPacing, ("value", Fmt.Num(stats.PacingConsistencyPercent))),
                    EvidenceItem.Of(TextKeys.EvSlowFrames, ("value", Fmt.Int(stats.SlowFrameCount)), ("percent", Fmt.Num(stats.SlowFramePercent))),
                },
            };
            if (!input.Frames.Any(fr => fr.GpuBusyMs.HasValue)) f.MissingMeasurements.Add(TextKeys.MissGpuBusy);
            if (sum.CpuMaxTemperatureC == null) f.MissingMeasurements.Add(TextKeys.MissCpuTemp);
            if (sum.GpuMaxTemperatureC == null) f.MissingMeasurements.Add(TextKeys.MissGpuTemp);
            f.MissingMeasurements.Add(TextKeys.MissProchot);
            findings.Add(f);
            recommendations.Add(RecommendationCatalog.Verify());
        }

        if (stats.PacingConsistencyPercent < 80.0 && stats.FrameCount >= 100)
        {
            findings.Add(new DiagnosticFinding
            {
                Id = "frame.pacing",
                Category = FindingCategory.FramePacing,
                Severity = stats.PacingConsistencyPercent < 70.0 ? Severity.Medium : Severity.Low,
                Confidence = ConfidenceLevel.ConfirmedObservation,
                TitleKey = TextKeys.FindingPacingTitle,
                DescriptionKey = TextKeys.FindingPacingDesc,
                SuspectedCauseKey = TextKeys.FindingPacingCause,
                Args = new()
                {
                    ["p99"] = Fmt.Num(stats.P99FrameTimeMs),
                    ["median"] = Fmt.Num(stats.MedianFrameTimeMs),
                    ["pacing"] = Fmt.Num(stats.PacingConsistencyPercent),
                },
                SupportingEvidence =
                {
                    EvidenceItem.Of(TextKeys.EvP99, ("value", Fmt.Num(stats.P99FrameTimeMs))),
                    EvidenceItem.Of(TextKeys.EvMedian, ("value", Fmt.Num(stats.MedianFrameTimeMs))),
                    EvidenceItem.Of(TextKeys.EvPacing, ("value", Fmt.Num(stats.PacingConsistencyPercent))),
                },
            });
        }

        // ---------------------------------------------------------------- telemetry context
        double? eventCpuAvg = null, eventGpuAvg = null, eventCpuTemp = null, eventGpuTemp = null, eventCpuClock = null, eventGpuClock = null, eventDisk = null;
        if (hasTelemetry && hasStutters)
        {
            var spikeEvents = input.Stutters.Where(e => e.Kind is StutterKind.IsolatedSpike or StutterKind.RepeatedSpikes or StutterKind.LongFreeze).ToList();
            if (spikeEvents.Count == 0) spikeEvents = input.Stutters.ToList();
            var cpuVals = new List<double>(); var gpuVals = new List<double>(); var cpuTemps = new List<double>();
            var gpuTemps = new List<double>(); var cpuClocks = new List<double>(); var gpuClocks = new List<double>(); var disks = new List<double>();
            var captureStart = input.CaptureStart ?? input.Telemetry[0].Timestamp;
            foreach (var e in spikeEvents)
            {
                double from = e.StartTimeSeconds - 1.0, to = e.StartTimeSeconds + e.DurationSeconds + 1.0;
                AddIf(cpuVals, TelemetryAggregator.AverageInWindow(input.Telemetry, captureStart, from, to, s => s.CpuTotalPercent));
                AddIf(gpuVals, TelemetryAggregator.AverageInWindow(input.Telemetry, captureStart, from, to, s => s.GpuUtilizationPercent));
                AddIf(cpuTemps, TelemetryAggregator.AverageInWindow(input.Telemetry, captureStart, from, to, s => s.CpuTemperatureC));
                AddIf(gpuTemps, TelemetryAggregator.AverageInWindow(input.Telemetry, captureStart, from, to, s => s.GpuTemperatureC));
                AddIf(cpuClocks, TelemetryAggregator.AverageInWindow(input.Telemetry, captureStart, from, to, s => s.CpuFrequencyMhz));
                AddIf(gpuClocks, TelemetryAggregator.AverageInWindow(input.Telemetry, captureStart, from, to, s => s.GpuCoreClockMhz));
                AddIf(disks, TelemetryAggregator.AverageInWindow(input.Telemetry, captureStart, from, to, s => s.DiskActivePercent));
            }
            eventCpuAvg = Avg(cpuVals); eventGpuAvg = Avg(gpuVals); eventCpuTemp = Avg(cpuTemps); eventGpuTemp = Avg(gpuTemps);
            eventCpuClock = cpuClocks.Count > 0 ? cpuClocks.Min() : null;
            eventGpuClock = gpuClocks.Count > 0 ? gpuClocks.Min() : null;
            eventDisk = Avg(disks);
        }

        double? cpuClockDropPct = null, gpuClockDropPct = null;
        if (eventCpuClock.HasValue && sum.CpuAvgFrequencyMhz is > 0 && eventCpuClock < sum.CpuAvgFrequencyMhz)
            cpuClockDropPct = (sum.CpuAvgFrequencyMhz.Value - eventCpuClock.Value) / sum.CpuAvgFrequencyMhz.Value * 100.0;
        if (eventGpuClock.HasValue && sum.GpuAvgCoreClockMhz is > 0 && eventGpuClock < sum.GpuAvgCoreClockMhz)
            gpuClockDropPct = (sum.GpuAvgCoreClockMhz.Value - eventGpuClock.Value) / sum.GpuAvgCoreClockMhz.Value * 100.0;

        bool thermalFinding = false;

        // ---------------------------------------------------------------- CPU limitation
        bool cpuHigh = (sum.CpuAvgPercent >= 80.0) || (sum.CpuMaxCorePercent >= 95.0);
        bool gpuLow = sum.GpuAvgPercent.HasValue && sum.GpuAvgPercent < 80.0;
        if (cpuHigh && (gpuLow || !sum.GpuAvgPercent.HasValue))
        {
            bool strong = (sum.CpuMaxCorePercent >= 95.0) || (sum.CpuAvgPercent >= 90.0 && sum.GpuAvgPercent is > 0 and < 70.0);
            var f = new DiagnosticFinding
            {
                Id = "cpu.limitation",
                Category = FindingCategory.Cpu,
                Severity = Severity.Medium,
                Confidence = strong ? ConfidenceLevel.HighConfidence : ConfidenceLevel.ModerateHypothesis,
                TitleKey = TextKeys.FindingCpuTitle,
                DescriptionKey = TextKeys.FindingCpuDesc,
                SuspectedCauseKey = TextKeys.FindingCpuCause,
                RecommendedActionKey = TextKeys.FindingCpuAction,
                NextTestKey = TextKeys.FindingCpuNext,
                VerificationKey = TextKeys.FindingCpuVerify,
                Args = new()
                {
                    ["cpu_avg"] = Fmt.Num(sum.CpuAvgPercent),
                    ["cpu_core"] = Fmt.Num(sum.CpuMaxCorePercent),
                    ["gpu_avg"] = Fmt.Num(sum.GpuAvgPercent),
                },
                SupportingEvidence =
                {
                    EvidenceItem.Of(TextKeys.EvCpuAvg, ("value", Fmt.Num(sum.CpuAvgPercent))),
                    EvidenceItem.Of(TextKeys.EvCpuCoreMax, ("value", Fmt.Num(sum.CpuMaxCorePercent))),
                    EvidenceItem.Of(TextKeys.EvGpuAvg, ("value", Fmt.Num(sum.GpuAvgPercent))),
                    EvidenceItem.Of(TextKeys.EvFpsLow, ("value", Fmt.Num(stats.OnePercentLowFps))),
                },
            };
            if (sum.GpuAvgPercent >= 70.0) f.ContradictingEvidence.Add(EvidenceItem.Of(TextKeys.EvContraGpuHigh, ("value", Fmt.Num(sum.GpuAvgPercent))));
            if (hasStutters && eventCpuAvg.HasValue && sum.CpuAvgPercent.HasValue && eventCpuAvg > sum.CpuAvgPercent + 10)
                f.SupportingEvidence.Add(EvidenceItem.Of(TextKeys.EvEventCpu, ("value", Fmt.Num(eventCpuAvg))));
            f.MissingMeasurements.Add(TextKeys.MissProchot);
            if (sum.CpuMaxPackagePowerW == null) f.MissingMeasurements.Add(TextKeys.MissCpuPower);
            f.MissingMeasurements.Add(TextKeys.MissPageFaults);
            findings.Add(f);
            recommendations.Add(RecommendationCatalog.Background());
            recommendations.Add(RecommendationCatalog.Verify());
        }

        // ---------------------------------------------------------------- CPU thermal / power
        if (hasStutters && cpuClockDropPct >= 8.0 && (eventCpuTemp >= 85.0 || sum.CpuMaxTemperatureC >= 90.0))
        {
            thermalFinding = true;
            var f = new DiagnosticFinding
            {
                Id = "cpu.thermal",
                Category = FindingCategory.Thermal,
                Severity = cpuClockDropPct >= 15.0 ? Severity.High : Severity.Medium,
                Confidence = ConfidenceLevel.ModerateHypothesis,
                TitleKey = TextKeys.FindingCpuThermalTitle,
                DescriptionKey = TextKeys.FindingCpuThermalDesc,
                SuspectedCauseKey = TextKeys.FindingCpuThermalCause,
                NextTestKey = TextKeys.FindingCpuThermalNext,
                VerificationKey = TextKeys.FindingCpuThermalVerify,
                StartTimeSeconds = input.Stutters.Min(e => e.StartTimeSeconds),
                EndTimeSeconds = input.Stutters.Max(e => e.StartTimeSeconds + e.DurationSeconds),
                Args = new()
                {
                    ["drop"] = Fmt.Num(cpuClockDropPct),
                    ["temp"] = Fmt.Num(eventCpuTemp ?? sum.CpuMaxTemperatureC),
                },
                SupportingEvidence =
                {
                    EvidenceItem.Of(TextKeys.EvCpuFreqDrop, ("value", Fmt.Num(cpuClockDropPct))),
                    EvidenceItem.Of(TextKeys.EvCpuTemp, ("value", Fmt.Num(eventCpuTemp ?? sum.CpuMaxTemperatureC))),
                    EvidenceItem.Of(TextKeys.EvStutterCount, ("value", Fmt.Int(input.Stutters.Count)), ("freq", Fmt.Num(stats.StutterFrequencyPerMinute))),
                },
                MissingMeasurements = { TextKeys.MissProchot, TextKeys.MissCpuPower },
            };
            if (sum.CpuMaxTemperatureC is > 0 and < 85.0) f.ContradictingEvidence.Add(EvidenceItem.Of(TextKeys.EvContraTempNormal, ("value", Fmt.Num(sum.CpuMaxTemperatureC))));
            findings.Add(f);
            recommendations.Add(RecommendationCatalog.Thermal());
            recommendations.Add(RecommendationCatalog.Verify());
        }

        // ---------------------------------------------------------------- GPU thermal
        if (hasStutters && gpuClockDropPct >= 8.0 && (eventGpuTemp >= 80.0 || sum.GpuMaxTemperatureC >= 83.0))
        {
            thermalFinding = true;
            var f = new DiagnosticFinding
            {
                Id = "gpu.thermal",
                Category = FindingCategory.Thermal,
                Severity = gpuClockDropPct >= 15.0 ? Severity.High : Severity.Medium,
                Confidence = ConfidenceLevel.ModerateHypothesis,
                TitleKey = TextKeys.FindingGpuThermalTitle,
                DescriptionKey = TextKeys.FindingGpuThermalDesc,
                SuspectedCauseKey = TextKeys.FindingGpuThermalCause,
                NextTestKey = TextKeys.FindingCpuThermalNext,
                VerificationKey = TextKeys.FindingCpuThermalVerify,
                StartTimeSeconds = input.Stutters.Min(e => e.StartTimeSeconds),
                EndTimeSeconds = input.Stutters.Max(e => e.StartTimeSeconds + e.DurationSeconds),
                Args = new()
                {
                    ["drop"] = Fmt.Num(gpuClockDropPct),
                    ["temp"] = Fmt.Num(eventGpuTemp ?? sum.GpuMaxTemperatureC),
                },
                SupportingEvidence =
                {
                    EvidenceItem.Of(TextKeys.EvGpuClockDrop, ("value", Fmt.Num(gpuClockDropPct))),
                    EvidenceItem.Of(TextKeys.EvGpuTemp, ("value", Fmt.Num(eventGpuTemp ?? sum.GpuMaxTemperatureC))),
                },
                MissingMeasurements = { TextKeys.MissProchot },
            };
            findings.Add(f);
            recommendations.Add(RecommendationCatalog.Thermal());
            recommendations.Add(RecommendationCatalog.Verify());
        }

        // ---------------------------------------------------------------- GPU-bound observation
        if (sum.GpuAvgPercent >= 90.0 && (sum.CpuAvgPercent == null || sum.CpuAvgPercent < 80.0))
        {
            double? gpuBusyAvg = null;
            var busy = input.Frames.Where(fr => fr.GpuBusyMs.HasValue).Select(fr => fr.GpuBusyMs!.Value).ToList();
            if (busy.Count > 0) gpuBusyAvg = busy.Average();
            var f = new DiagnosticFinding
            {
                Id = "gpu.bound",
                Category = FindingCategory.Gpu,
                Severity = Severity.Info,
                Confidence = ConfidenceLevel.ConfirmedObservation,
                TitleKey = TextKeys.FindingGpuTitle,
                DescriptionKey = TextKeys.FindingGpuDesc,
                SuspectedCauseKey = TextKeys.FindingGpuCause,
                Args = new()
                {
                    ["gpu_avg"] = Fmt.Num(sum.GpuAvgPercent),
                    ["gpu_busy"] = Fmt.Num(gpuBusyAvg),
                    ["frame"] = Fmt.Num(stats.MedianFrameTimeMs),
                },
                SupportingEvidence =
                {
                    EvidenceItem.Of(TextKeys.EvGpuAvg, ("value", Fmt.Num(sum.GpuAvgPercent))),
                    EvidenceItem.Of(TextKeys.EvFpsAvg, ("value", Fmt.Num(stats.AverageFps))),
                },
            };
            if (gpuBusyAvg.HasValue) f.SupportingEvidence.Add(EvidenceItem.Of(TextKeys.EvGpuBusy, ("value", Fmt.Num(gpuBusyAvg))));
            findings.Add(f);
            recommendations.Add(RecommendationCatalog.Graphics());
        }

        // ---------------------------------------------------------------- memory pressure
        double? availPct = null;
        if (sum.RamMinAvailableMb.HasValue && input.Hardware.RamTotalGb > 0)
            availPct = sum.RamMinAvailableMb.Value / (input.Hardware.RamTotalGb * 1024.0) * 100.0;
        bool memPressure = (availPct.HasValue && availPct < 8.0) || sum.RamMaxUsedPercent >= 92.0 || sum.CommitMaxUsedPercent >= 95.0;
        if (memPressure)
        {
            bool strong = sum.RamMaxUsedPercent >= 96.0 || (availPct.HasValue && availPct < 4.0);
            var f = new DiagnosticFinding
            {
                Id = "memory.pressure",
                Category = FindingCategory.Memory,
                Severity = strong ? Severity.High : Severity.Medium,
                Confidence = strong ? ConfidenceLevel.HighConfidence : ConfidenceLevel.ModerateHypothesis,
                TitleKey = TextKeys.FindingMemoryTitle,
                DescriptionKey = TextKeys.FindingMemoryDesc,
                SuspectedCauseKey = TextKeys.FindingMemoryCause,
                NextTestKey = TextKeys.FindingMemoryNext,
                VerificationKey = TextKeys.FindingMemoryVerify,
                Args = new()
                {
                    ["avail"] = Fmt.Num(sum.RamMinAvailableMb, "0"),
                    ["used"] = Fmt.Num(sum.RamMaxUsedPercent),
                },
                SupportingEvidence =
                {
                    EvidenceItem.Of(TextKeys.EvRamUsed, ("value", Fmt.Num(sum.RamMaxUsedPercent))),
                    EvidenceItem.Of(TextKeys.EvRamAvail, ("value", Fmt.Num(sum.RamMinAvailableMb, "0"))),
                },
                MissingMeasurements = { TextKeys.MissPageFaults },
            };
            if (sum.CommitMaxUsedPercent.HasValue) f.SupportingEvidence.Add(EvidenceItem.Of(TextKeys.EvCommit, ("value", Fmt.Num(sum.CommitMaxUsedPercent))));
            if (sum.RamMaxUsedPercent is > 0 and < 85.0) f.ContradictingEvidence.Add(EvidenceItem.Of(TextKeys.EvContraRamOk, ("value", Fmt.Num(sum.RamMinAvailableMb, "0"))));
            findings.Add(f);
            recommendations.Add(RecommendationCatalog.Memory());
            recommendations.Add(RecommendationCatalog.Verify());
        }

        // ---------------------------------------------------------------- storage contention
        if (hasStutters && sum.DiskMaxActivePercent >= 80.0)
        {
            double? diskAtEvents = eventDisk;
            bool strong = diskAtEvents >= 90.0;
            var f = new DiagnosticFinding
            {
                Id = "storage.contention",
                Category = FindingCategory.Storage,
                Severity = strong ? Severity.Medium : Severity.Low,
                Confidence = strong ? ConfidenceLevel.ModerateHypothesis : ConfidenceLevel.LowConfidence,
                TitleKey = TextKeys.FindingStorageTitle,
                DescriptionKey = TextKeys.FindingStorageDesc,
                SuspectedCauseKey = TextKeys.FindingStorageCause,
                Args = new() { ["disk"] = Fmt.Num(diskAtEvents ?? sum.DiskMaxActivePercent) },
                SupportingEvidence =
                {
                    EvidenceItem.Of(TextKeys.EvDiskActive, ("value", Fmt.Num(diskAtEvents ?? sum.DiskMaxActivePercent))),
                    EvidenceItem.Of(TextKeys.EvStutterCount, ("value", Fmt.Int(input.Stutters.Count)), ("freq", Fmt.Num(stats.StutterFrequencyPerMinute))),
                },
                MissingMeasurements = { TextKeys.MissPerProcessIo },
            };
            if (sum.DiskMaxActivePercent < 50.0) f.ContradictingEvidence.Add(EvidenceItem.Of(TextKeys.EvContraDiskLow, ("value", Fmt.Num(sum.DiskMaxActivePercent))));
            findings.Add(f);
            recommendations.Add(RecommendationCatalog.Storage());
            recommendations.Add(RecommendationCatalog.Verify());
        }

        // ---------------------------------------------------------------- high temperature observation (no throttling proof)
        if (!thermalFinding && (sum.CpuMaxTemperatureC >= 90.0 || sum.GpuMaxTemperatureC >= 85.0))
        {
            var f = new DiagnosticFinding
            {
                Id = "thermal.high_temperature",
                Category = FindingCategory.Thermal,
                Severity = Severity.Low,
                Confidence = ConfidenceLevel.ConfirmedObservation,
                TitleKey = TextKeys.FindingHighTempTitle,
                DescriptionKey = TextKeys.FindingHighTempDesc,
                SuspectedCauseKey = TextKeys.FindingHighTempCause,
                Args = new()
                {
                    ["cpu_temp"] = Fmt.Num(sum.CpuMaxTemperatureC),
                    ["gpu_temp"] = Fmt.Num(sum.GpuMaxTemperatureC),
                },
                SupportingEvidence =
                {
                    EvidenceItem.Of(TextKeys.EvCpuTemp, ("value", Fmt.Num(sum.CpuMaxTemperatureC))),
                    EvidenceItem.Of(TextKeys.EvGpuTemp, ("value", Fmt.Num(sum.GpuMaxTemperatureC))),
                },
                MissingMeasurements = { TextKeys.MissProchot },
            };
            if (cpuClockDropPct == null && gpuClockDropPct == null) f.ContradictingEvidence.Add(EvidenceItem.Of(TextKeys.EvContraNoClockDrop));
            findings.Add(f);
            recommendations.Add(RecommendationCatalog.Thermal());
        }

        // ---------------------------------------------------------------- captured process CPU
        if (sum.ProcessAvgCpuPercent >= 85.0)
        {
            findings.Add(new DiagnosticFinding
            {
                Id = "process.cpu",
                Category = FindingCategory.Cpu,
                Severity = Severity.Low,
                Confidence = ConfidenceLevel.ConfirmedObservation,
                TitleKey = TextKeys.FindingProcessCpuTitle,
                DescriptionKey = TextKeys.FindingProcessCpuDesc,
                SuspectedCauseKey = TextKeys.FindingProcessCpuTitle,
                Args = new() { ["proc_cpu"] = Fmt.Num(sum.ProcessAvgCpuPercent) },
                SupportingEvidence = { EvidenceItem.Of(TextKeys.EvProcessCpu, ("value", Fmt.Num(sum.ProcessAvgCpuPercent))) },
            });
        }

        // ---------------------------------------------------------------- network
        if (input.Network != null)
        {
            var net = input.Network;
            if (net.LossPercent >= 2.0 || net.JitterMs >= 30.0 || net.AvgRttMs >= 150.0)
            {
                bool strong = net.LossPercent >= 5.0 || net.JitterMs >= 60.0;
                var f = new DiagnosticFinding
                {
                    Id = "network.instability",
                    Category = FindingCategory.Network,
                    Severity = strong ? Severity.Medium : Severity.Low,
                    Confidence = ConfidenceLevel.ConfirmedObservation,
                    TitleKey = TextKeys.FindingNetworkTitle,
                    DescriptionKey = TextKeys.FindingNetworkDesc,
                    SuspectedCauseKey = TextKeys.FindingNetworkCause,
                    Args = new()
                    {
                        ["endpoint"] = net.Endpoint,
                        ["loss"] = Fmt.Num(net.LossPercent),
                        ["avg"] = Fmt.Num(net.AvgRttMs),
                        ["jitter"] = Fmt.Num(net.JitterMs),
                    },
                    SupportingEvidence =
                    {
                        EvidenceItem.Of(TextKeys.EvNetLoss, ("value", Fmt.Num(net.LossPercent))),
                        EvidenceItem.Of(TextKeys.EvNetJitter, ("value", Fmt.Num(net.JitterMs))),
                        EvidenceItem.Of(TextKeys.EvNetRtt, ("value", Fmt.Num(net.AvgRttMs))),
                    },
                    MissingMeasurements = { TextKeys.MissGameServerLatency },
                };
                findings.Add(f);
                recommendations.Add(RecommendationCatalog.Network());
            }
        }

        // ---------------------------------------------------------------- no anomaly
        bool anyProblem = findings.Any(f => f.Severity >= Severity.Low && f.Category != FindingCategory.DataQuality);
        if (!anyProblem && !hasStutters && !shortCapture)
        {
            findings.Add(new DiagnosticFinding
            {
                Id = "frame.no_anomaly",
                Category = FindingCategory.FramePacing,
                Severity = Severity.Info,
                Confidence = ConfidenceLevel.ConfirmedObservation,
                TitleKey = TextKeys.FindingNoAnomalyTitle,
                DescriptionKey = TextKeys.FindingNoAnomalyDesc,
                SuspectedCauseKey = TextKeys.FindingNoAnomalyTitle,
                Args = new()
                {
                    ["duration"] = Fmt.Num(stats.DurationSeconds),
                    ["fps"] = Fmt.Num(stats.AverageFps),
                    ["low"] = Fmt.Num(stats.OnePercentLowFps),
                },
                SupportingEvidence =
                {
                    EvidenceItem.Of(TextKeys.EvFpsAvg, ("value", Fmt.Num(stats.AverageFps))),
                    EvidenceItem.Of(TextKeys.EvFpsLow, ("value", Fmt.Num(stats.OnePercentLowFps))),
                    EvidenceItem.Of(TextKeys.EvPacing, ("value", Fmt.Num(stats.PacingConsistencyPercent))),
                },
            });
            recommendations.Add(RecommendationCatalog.Baseline());
        }

        // ---------------------------------------------------------------- status
        SystemStatus status;
        if (insufficient) status = SystemStatus.InsufficientData;
        else if (findings.Any(f => f.Severity >= Severity.High)) status = SystemStatus.PerformanceInstability;
        else if (findings.Any(f => f.Severity >= Severity.Low)) status = SystemStatus.PotentialIssue;
        else status = SystemStatus.Normal;

        return BuildReport(status, findings, recommendations, limitations, stats, sum);
    }

    private static DiagnosticReport BuildReport(SystemStatus status, List<DiagnosticFinding> findings, List<Recommendation> recommendations, List<string> limitations, FrameTimeStats stats, TelemetrySummary sum)
    {
        var ordered = findings.OrderByDescending(f => f.Severity).ThenBy(f => f.Category).ToList();
        var recs = recommendations.GroupBy(r => r.Id).Select(g => g.First()).OrderByDescending(r => r.Priority).ToList();

        string statusKey = status switch
        {
            SystemStatus.Normal => TextKeys.StatusNormal,
            SystemStatus.PotentialIssue => TextKeys.StatusPotentialIssue,
            SystemStatus.PerformanceInstability => TextKeys.StatusPerformanceInstability,
            _ => TextKeys.StatusInsufficientData,
        };

        string summaryKey;
        var summaryArgs = new Dictionary<string, object?>();
        switch (status)
        {
            case SystemStatus.Normal:
                summaryKey = TextKeys.SummaryNormal;
                summaryArgs["fps"] = Fmt.Num(stats.AverageFps);
                summaryArgs["low"] = Fmt.Num(stats.OnePercentLowFps);
                summaryArgs["stutters"] = Fmt.Int(stats.StutterEventCount);
                break;
            case SystemStatus.PotentialIssue:
                summaryKey = TextKeys.SummaryPotentialIssue;
                summaryArgs["count"] = Fmt.Int(ordered.Count(f => f.Severity >= Severity.Low));
                break;
            case SystemStatus.PerformanceInstability:
                summaryKey = TextKeys.SummaryPerformanceInstability;
                summaryArgs["stutters"] = Fmt.Int(stats.StutterEventCount);
                summaryArgs["freq"] = Fmt.Num(stats.StutterFrequencyPerMinute);
                summaryArgs["pacing"] = Fmt.Num(stats.PacingConsistencyPercent);
                break;
            default:
                summaryKey = TextKeys.SummaryInsufficientData;
                summaryArgs["frames"] = Fmt.Int(stats.FrameCount);
                summaryArgs["duration"] = Fmt.Num(stats.DurationSeconds);
                break;
        }

        return new DiagnosticReport
        {
            GeneratedAt = DateTimeOffset.Now,
            Status = status,
            StatusKey = statusKey,
            SummaryKey = summaryKey,
            SummaryArgs = summaryArgs,
            Findings = ordered,
            Recommendations = recs,
            Limitations = limitations.Distinct().ToList(),
            FrameStats = stats,
            Telemetry = sum,
        };
    }

    private static void AddIf(List<double> list, double? value)
    {
        if (value.HasValue && double.IsFinite(value.Value)) list.Add(value.Value);
    }

    private static double? Avg(List<double> list) => list.Count == 0 ? null : list.Average();
}
