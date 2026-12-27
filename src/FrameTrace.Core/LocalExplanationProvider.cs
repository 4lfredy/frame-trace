using System.Text;
using FrameTrace.Domain;

namespace FrameTrace.Core;

/// <summary>
/// Deterministic, local explanation of a diagnostic report. It is the default "AI" output and the fallback
/// whenever the optional remote AI layer is disabled, unconsented, unconfigured or fails.
/// </summary>
public static class LocalExplanationProvider
{
    public static string Explain(CaptureSession session) => Explain(session, Localizer.Current);

    public static string Explain(CaptureSession session, Language language)
    {
        string T(string key) => Localizer.T(key, language);
        string F(string key, IReadOnlyDictionary<string, object?>? args) => Localizer.Format(key, args, language);
        string FP(string key, params (string Name, object? Value)[] args)
        {
            var d = new Dictionary<string, object?>();
            foreach (var (name, value) in args) d[name] = value;
            return Localizer.Format(key, d, language);
        }

        var report = session.Report;
        var stats = session.FrameStats;
        var sb = new StringBuilder();

        sb.AppendLine(T(TextKeys.ExplainTitle));
        sb.AppendLine(new string('─', 44));
        if (session.IsSynthetic) sb.AppendLine(T(TextKeys.ExplainSynthetic));
        sb.AppendLine($"{T(TextKeys.ReportStatus)}: {Localizer.Status(report.Status, language)}");
        sb.AppendLine(F(report.SummaryKey, report.SummaryArgs));
        sb.AppendLine();

        sb.AppendLine($"■ {T(TextKeys.ExplainKeyNumbers)}");
        sb.AppendLine("  " + FP(TextKeys.EvFpsAvg, ("value", Fmt.Num(stats.AverageFps))));
        sb.AppendLine("  " + FP(TextKeys.EvFpsLow, ("value", Fmt.Num(stats.OnePercentLowFps))));
        sb.AppendLine("  " + FP(TextKeys.EvP95, ("value", Fmt.Num(stats.P95FrameTimeMs))));
        sb.AppendLine("  " + FP(TextKeys.EvP99, ("value", Fmt.Num(stats.P99FrameTimeMs))));
        sb.AppendLine("  " + FP(TextKeys.EvPacing, ("value", Fmt.Num(stats.PacingConsistencyPercent))));
        sb.AppendLine("  " + FP(TextKeys.EvStutterCount, ("value", Fmt.Int(stats.StutterEventCount)), ("freq", Fmt.Num(stats.StutterFrequencyPerMinute))));
        sb.AppendLine();

        sb.AppendLine($"■ {T(TextKeys.ExplainFindings)}");
        if (report.Findings.Count == 0)
        {
            sb.AppendLine("  " + T(TextKeys.ExplainNoFindings));
        }
        foreach (var f in report.Findings)
        {
            sb.AppendLine();
            sb.AppendLine($"  ▸ {T(f.TitleKey)}  [{Localizer.Confidence(f.Confidence, language)} · {Localizer.Severity(f.Severity, language)}]");
            sb.AppendLine("    " + F(f.DescriptionKey, f.Args));
            sb.AppendLine("    " + T(TextKeys.ReportCause) + ": " + T(f.SuspectedCauseKey));
            if (f.SupportingEvidence.Count > 0)
            {
                sb.AppendLine("    " + T(TextKeys.ExplainEvidence) + ":");
                foreach (var ev in f.SupportingEvidence) sb.AppendLine("      • " + F(ev.Key, ev.Args));
            }
            if (f.ContradictingEvidence.Count > 0)
            {
                sb.AppendLine("    " + T(TextKeys.ExplainContradicting) + ":");
                foreach (var ev in f.ContradictingEvidence) sb.AppendLine("      • " + F(ev.Key, ev.Args));
            }
            if (f.MissingMeasurements.Count > 0)
            {
                sb.AppendLine("    " + T(TextKeys.ExplainMissing) + ":");
                foreach (var m in f.MissingMeasurements) sb.AppendLine("      • " + T(m));
            }
            if (!string.IsNullOrEmpty(f.NextTestKey)) sb.AppendLine("    " + T(TextKeys.ExplainNextTest) + ": " + T(f.NextTestKey));
            if (!string.IsNullOrEmpty(f.VerificationKey)) sb.AppendLine("    " + T(TextKeys.ExplainVerification) + ": " + T(f.VerificationKey));
        }
        sb.AppendLine();

        if (report.Recommendations.Count > 0)
        {
            sb.AppendLine($"■ {T(TextKeys.ExplainRecs)}");
            int i = 1;
            foreach (var r in report.Recommendations)
            {
                sb.AppendLine($"  {i++}. {T(r.TitleKey)}");
                sb.AppendLine("     " + T(TextKeys.ExplainWhy) + " " + T(r.WhyKey));
                sb.AppendLine("     " + T(TextKeys.ExplainCheck) + " " + T(r.CheckKey));
                sb.AppendLine("     " + T(TextKeys.ExplainConfirm) + " " + T(r.ConfirmationKey));
            }
            sb.AppendLine();
        }

        if (report.Limitations.Count > 0)
        {
            sb.AppendLine($"■ {T(TextKeys.ExplainLimits)}");
            foreach (var l in report.Limitations) sb.AppendLine("  • " + T(l));
            sb.AppendLine();
        }

        sb.AppendLine(new string('─', 44));
        sb.AppendLine(T(TextKeys.ExplainFooter));
        return sb.ToString();
    }
}
