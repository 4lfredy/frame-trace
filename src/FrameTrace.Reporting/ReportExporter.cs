using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FrameTrace.Core;
using FrameTrace.Domain;

namespace FrameTrace.Reporting;

/// <summary>
/// Exports a capture session as a polished printable HTML report, JSON or CSV. Reports never include personal
/// file paths, usernames or other sensitive identifiers.
/// </summary>
public static class ReportExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string ToJson(CaptureSession session)
    {
        var safe = new
        {
            session.Id,
            session.Name,
            session.GameName,
            session.ProcessName,
            session.ProcessId,
            session.StartedAt,
            session.EndedAt,
            session.DurationSeconds,
            session.Mode,
            session.IsSynthetic,
            session.Notes,
            session.FrameStats,
            session.Telemetry,
            session.StutterEvents,
            session.Report,
            session.Hardware,
            session.FrameSeries,
            session.TelemetrySeries,
            session.Network,
        };
        return JsonSerializer.Serialize(safe, JsonOptions);
    }

    public static string ToCsv(CaptureSession session)
    {
        var sb = new StringBuilder();
        sb.AppendLine("time_seconds,avg_fps,avg_frame_time_ms,max_frame_time_ms,cpu_percent,gpu_percent,cpu_temp_c,gpu_temp_c,ram_used_percent,disk_active_percent");
        var telemetry = session.TelemetrySeries;
        DateTimeOffset start = session.StartedAt;
        for (int i = 0; i < session.FrameSeries.Count; i++)
        {
            var f = session.FrameSeries[i];
            TelemetrySample? t = null;
            if (telemetry.Count > 0)
            {
                double target = (telemetry[0].Timestamp - start).TotalSeconds + f.TimeSeconds;
                t = telemetry.OrderBy(x => Math.Abs((x.Timestamp - start).TotalSeconds - target)).First();
            }
            sb.Append(F(f.TimeSeconds)).Append(',')
              .Append(F(f.Fps)).Append(',')
              .Append(F(f.AverageFrameTimeMs)).Append(',')
              .Append(F(f.MaxFrameTimeMs)).Append(',')
              .Append(F(t?.CpuTotalPercent)).Append(',')
              .Append(F(t?.GpuUtilizationPercent)).Append(',')
              .Append(F(t?.CpuTemperatureC)).Append(',')
              .Append(F(t?.GpuTemperatureC)).Append(',')
              .Append(F(t?.RamUsedPercent)).Append(',')
              .Append(F(t?.DiskActivePercent)).AppendLine();
        }
        return sb.ToString();
    }

    public static string ToHtml(CaptureSession session, Language language = Language.Persian)
    {
        bool fa = language == Language.Persian;
        string dir = fa ? "rtl" : "ltr";
        string lang = fa ? "fa" : "en";
        string T(string key) => Localizer.T(key, language);
        string L(string key, IReadOnlyDictionary<string, object?>? args) => Localizer.Format(key, args, language);
        string E(string? s) => WebUtility.HtmlEncode(s ?? "");
        var stats = session.FrameStats;
        var report = session.Report;
        var hw = session.Hardware;
        var sb = new StringBuilder();

        sb.Append("<!doctype html><html lang=\"").Append(lang).Append("\" dir=\"").Append(dir).Append("\"><head><meta charset=\"utf-8\">");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        sb.Append("<title>").Append(E(T(TextKeys.ReportTitle))).Append(" — ").Append(E(session.Name)).Append("</title>");
        sb.Append("<style>").Append(Css).Append("</style></head><body><div class=\"page\">");

        // hero
        sb.Append("<header class=\"hero\"><div class=\"brand\"><div class=\"logo\">◈</div><div><h1>FRAME TRACE</h1><p>")
          .Append(E(T(TextKeys.ReportTitle))).Append("</p></div></div><div class=\"status st-").Append((int)report.Status).Append("\">")
          .Append(E(Localizer.Status(report.Status, language))).Append("</div></header>");

        if (session.IsSynthetic)
            sb.Append("<div class=\"notice\">").Append(E(T(TextKeys.ReportSyntheticNotice))).Append("</div>");

        // meta
        sb.Append("<section class=\"meta\">");
        Meta(sb, T(TextKeys.ReportSession), session.Name);
        Meta(sb, T(TextKeys.ReportGame), string.IsNullOrWhiteSpace(session.ProcessName) ? session.GameName : $"{session.GameName} ({session.ProcessName})");
        Meta(sb, T(TextKeys.ReportDuration), F(stats.DurationSeconds) + (fa ? " ثانیه" : " s"));
        Meta(sb, T(TextKeys.ReportMode), T(session.Mode == CaptureMode.Synthetic ? TextKeys.ReportModeSynthetic : TextKeys.ReportModePresentMon));
        Meta(sb, T(TextKeys.ReportGenerated), report.GeneratedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        sb.Append("</section>");

        // summary
        sb.Append("<section class=\"card\"><h2>").Append(E(T(TextKeys.ReportSummary))).Append("</h2><p class=\"summary\">")
          .Append(E(L(report.SummaryKey, report.SummaryArgs))).Append("</p></section>");

        // key stats
        sb.Append("<section><h2>").Append(E(T(TextKeys.ReportKeyStats))).Append("</h2><div class=\"stats\">");
        Stat(sb, "FPS", F(stats.AverageFps), "avg");
        Stat(sb, "1% Low", F(stats.OnePercentLowFps), "low");
        Stat(sb, fa ? "میانهٔ فریم" : "Median frame", F(stats.MedianFrameTimeMs) + " ms", "");
        Stat(sb, "P95", F(stats.P95FrameTimeMs) + " ms", "");
        Stat(sb, "P99", F(stats.P99FrameTimeMs) + " ms", "");
        Stat(sb, fa ? "فریم‌های کند" : "Slow frames", Fmt.Int(stats.SlowFrameCount) + " (" + F(stats.SlowFramePercent) + "%)", "");
        Stat(sb, fa ? "رخدادهای لگ" : "Stutter events", Fmt.Int(stats.StutterEventCount) + " · " + F(stats.StutterFrequencyPerMinute) + "/min", "");
        Stat(sb, fa ? "سازگاری آهنگ" : "Pacing", F(stats.PacingConsistencyPercent) + "%", "");
        sb.Append("</div></section>");

        // charts
        sb.Append("<section><h2>").Append(E(T(TextKeys.ReportCharts))).Append("</h2>");
        var markers = session.StutterEvents.Where(e => e.Kind != StutterKind.PerformanceDegradation).Select(e => e.StartTimeSeconds).ToList();
        var framePts = session.FrameSeries.Select(p => (p.TimeSeconds, p.AverageFrameTimeMs)).ToList();
        if (framePts.Count >= 2)
        {
            sb.Append("<div class=\"chart\"><h3>").Append(E(T(TextKeys.ReportFrameChart))).Append("</h3>")
              .Append(SvgChart.Line(framePts, "#34d399", 900, 200, markers: markers, unit: " ms")).Append("</div>");
        }
        var cpuPts = TelemetryPoints(session, s => s.CpuTotalPercent);
        var gpuPts = TelemetryPoints(session, s => s.GpuUtilizationPercent);
        var tempPts = TelemetryPoints(session, s => s.CpuTemperatureC);
        var gpuTempPts = TelemetryPoints(session, s => s.GpuTemperatureC);
        var ramPts = TelemetryPoints(session, s => s.RamUsedPercent);
        sb.Append("<div class=\"chart-grid\">");
        Chart(sb, T(TextKeys.ReportCpuChart), cpuPts, "#38bdf8", 0, 100);
        Chart(sb, T(TextKeys.ReportGpuChart), gpuPts, "#a3e635", 0, 100);
        Chart(sb, T(TextKeys.ReportTempChart), tempPts, "#fbbf24", null, null);
        Chart(sb, fa ? "دمای GPU (°C)" : "GPU temperature (°C)", gpuTempPts, "#fb923c", null, null);
        Chart(sb, T(TextKeys.ReportRamChart), ramPts, "#c084fc", 0, 100);
        sb.Append("</div></section>");

        // stutter timeline
        if (session.StutterEvents.Count > 0)
        {
            sb.Append("<section><h2>").Append(E(T(TextKeys.ReportStutterTimeline))).Append("</h2><table><thead><tr>");
            sb.Append("<th>#</th><th>").Append(E(fa ? "زمان" : "Time")).Append("</th><th>").Append(E(fa ? "نوع" : "Kind")).Append("</th><th>")
              .Append(E(fa ? "مدت" : "Duration")).Append("</th><th>").Append(E(fa ? "بیشترین فریم‌تایم" : "Peak frame time")).Append("</th><th>")
              .Append(E(fa ? "نسبت به خط پایه" : "Ratio to baseline")).Append("</th></tr></thead><tbody>");
            foreach (var ev in session.StutterEvents)
            {
                sb.Append("<tr><td>").Append(ev.Index + 1).Append("</td><td>").Append(F(ev.StartTimeSeconds)).Append(" s</td><td>")
                  .Append(E(Localizer.StutterKind(ev.Kind, language))).Append("</td><td>").Append(F(ev.DurationSeconds)).Append(" ms</td><td>")
                  .Append(F(ev.PeakFrameTimeMs)).Append(" ms</td><td>").Append(F(ev.SeverityRatio)).Append("×</td></tr>");
            }
            sb.Append("</tbody></table></section>");
        }

        // findings
        sb.Append("<section><h2>").Append(E(T(TextKeys.ReportFindings))).Append("</h2>");
        if (report.Findings.Count == 0) sb.Append("<p class=\"muted\">").Append(E(T(TextKeys.ReportNoFindings))).Append("</p>");
        foreach (var f in report.Findings)
        {
            sb.Append("<article class=\"finding sev-").Append((int)f.Severity).Append("\"><div class=\"finding-head\"><h3>").Append(E(T(f.TitleKey))).Append("</h3><div class=\"badges\">");
            sb.Append("<span class=\"badge conf-").Append((int)f.Confidence).Append("\">").Append(E(Localizer.Confidence(f.Confidence, language))).Append("</span>");
            sb.Append("<span class=\"badge sev\">").Append(E(Localizer.Severity(f.Severity, language))).Append("</span>");
            sb.Append("<span class=\"badge cat\">").Append(E(Localizer.Category(f.Category, language))).Append("</span></div></div>");
            sb.Append("<p class=\"desc\">").Append(E(L(f.DescriptionKey, f.Args))).Append("</p>");
            sb.Append("<p><b>").Append(E(T(TextKeys.ReportCause))).Append(":</b> ").Append(E(T(f.SuspectedCauseKey))).Append("</p>");
            if (f.SupportingEvidence.Count > 0 || f.ContradictingEvidence.Count > 0 || f.MissingMeasurements.Count > 0)
            {
                sb.Append("<div class=\"cols\">");
                if (f.SupportingEvidence.Count > 0)
                {
                    sb.Append("<div><h4>").Append(E(T(TextKeys.ReportEvidence))).Append("</h4><ul>");
                    foreach (var ev in f.SupportingEvidence) sb.Append("<li>").Append(E(L(ev.Key, ev.Args))).Append("</li>");
                    sb.Append("</ul></div>");
                }
                if (f.ContradictingEvidence.Count > 0)
                {
                    sb.Append("<div><h4>").Append(E(T(TextKeys.ReportContradicting))).Append("</h4><ul>");
                    foreach (var ev in f.ContradictingEvidence) sb.Append("<li>").Append(E(L(ev.Key, ev.Args))).Append("</li>");
                    sb.Append("</ul></div>");
                }
                if (f.MissingMeasurements.Count > 0)
                {
                    sb.Append("<div><h4>").Append(E(T(TextKeys.ReportMissing))).Append("</h4><ul>");
                    foreach (var m in f.MissingMeasurements) sb.Append("<li>").Append(E(T(m))).Append("</li>");
                    sb.Append("</ul></div>");
                }
                sb.Append("</div>");
            }
            if (!string.IsNullOrEmpty(f.RecommendedActionKey)) sb.Append("<p><b>").Append(E(T(TextKeys.ReportAction))).Append(":</b> ").Append(E(T(f.RecommendedActionKey))).Append("</p>");
            if (!string.IsNullOrEmpty(f.NextTestKey)) sb.Append("<p><b>").Append(E(T(TextKeys.ReportNextTest))).Append(":</b> ").Append(E(T(f.NextTestKey))).Append("</p>");
            if (!string.IsNullOrEmpty(f.VerificationKey)) sb.Append("<p><b>").Append(E(T(TextKeys.ReportVerification))).Append(":</b> ").Append(E(T(f.VerificationKey))).Append("</p>");
            sb.Append("</article>");
        }
        sb.Append("</section>");

        // recommendations
        if (report.Recommendations.Count > 0)
        {
            sb.Append("<section><h2>").Append(E(T(TextKeys.ReportRecommendations))).Append("</h2>");
            foreach (var r in report.Recommendations)
            {
                sb.Append("<article class=\"rec\"><h3>").Append(E(T(r.TitleKey))).Append("</h3>");
                sb.Append("<p><b>").Append(E(T(TextKeys.ReportWhy))).Append("</b> ").Append(E(T(r.WhyKey))).Append("</p>");
                sb.Append("<p><b>").Append(E(T(TextKeys.ReportCheck))).Append("</b> ").Append(E(T(r.CheckKey))).Append("</p>");
                sb.Append("<p><b>").Append(E(T(TextKeys.ReportConfirm))).Append("</b> ").Append(E(T(r.ConfirmationKey))).Append("</p></article>");
            }
            sb.Append("</section>");
        }

        // hardware + test conditions
        sb.Append("<section><h2>").Append(E(T(TextKeys.ReportHardware))).Append("</h2><table class=\"kv\"><tbody>");
        Kv(sb, "CPU", hw.CpuName + (hw.CpuPhysicalCores > 0 ? $" ({hw.CpuPhysicalCores}C/{hw.CpuLogicalProcessors}T)" : ""));
        Kv(sb, "GPU", hw.GpuName);
        Kv(sb, fa ? "حافظه (RAM)" : "Memory (RAM)", hw.RamTotalGb > 0 ? $"{F(hw.RamTotalGb)} GB — {hw.RamConfiguration}" : hw.RamConfiguration);
        Kv(sb, fa ? "ذخیره‌سازی" : "Storage", string.Join(" · ", hw.StorageDevices));
        Kv(sb, fa ? "ویندوز" : "Windows", hw.WindowsVersion);
        Kv(sb, fa ? "پروفایل توان" : "Power profile", hw.PowerProfile);
        Kv(sb, fa ? "نمایشگر" : "Display", hw.DisplayWidth > 0 ? $"{hw.DisplayWidth}×{hw.DisplayHeight} @ {hw.RefreshRateHz} Hz" : "");
        Kv(sb, fa ? "مادربرد" : "Motherboard", hw.Motherboard);
        sb.Append("</tbody></table></section>");

        sb.Append("<section><h2>").Append(E(T(TextKeys.ReportTestConditions))).Append("</h2><table class=\"kv\"><tbody>");
        Kv(sb, fa ? "پردازش تحت ضبط" : "Captured process", $"{session.ProcessName} (PID {session.ProcessId})");
        Kv(sb, fa ? "شروع" : "Started", session.StartedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        Kv(sb, fa ? "پایان" : "Ended", session.EndedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        Kv(sb, fa ? "تعداد فریم" : "Frames", Fmt.Int(stats.FrameCount));
        Kv(sb, fa ? "فریم‌های Dropped" : "Dropped frames", F(stats.DroppedFramePercent) + "%");
        if (session.Network != null)
            Kv(sb, fa ? "شبکه" : "Network", $"{session.Network.Endpoint}: loss {F(session.Network.LossPercent)}%, RTT {F(session.Network.AvgRttMs)} ms, jitter {F(session.Network.JitterMs)} ms");
        sb.Append("</tbody></table></section>");

        if (report.Limitations.Count > 0)
        {
            sb.Append("<section><h2>").Append(E(T(TextKeys.ReportLimitations))).Append("</h2><ul class=\"limits\">");
            foreach (var l in report.Limitations) sb.Append("<li>").Append(E(T(l))).Append("</li>");
            sb.Append("</ul></section>");
        }

        if (!string.IsNullOrWhiteSpace(session.Notes))
        {
            sb.Append("<section class=\"card\"><h2>").Append(E(T(TextKeys.ReportNotes))).Append("</h2><p>").Append(E(session.Notes)).Append("</p></section>");
        }

        sb.Append("<footer>").Append(E(T(TextKeys.ReportFooter))).Append("</footer>");
        sb.Append("</div></body></html>");
        return sb.ToString();
    }

    private static List<(double X, double Y)> TelemetryPoints(CaptureSession session, Func<TelemetrySample, double?> selector)
    {
        var list = new List<(double, double)>();
        foreach (var s in session.TelemetrySeries)
        {
            var v = selector(s);
            if (v.HasValue && double.IsFinite(v.Value))
                list.Add(((s.Timestamp - session.StartedAt).TotalSeconds, v.Value));
        }
        return list;
    }

    private static void Chart(StringBuilder sb, string title, List<(double X, double Y)> pts, string color, double? min, double? max)
    {
        if (pts.Count < 2) return;
        sb.Append("<div class=\"chart small\"><h3>").Append(WebUtility.HtmlEncode(title)).Append("</h3>")
          .Append(SvgChart.Line(pts, color, 420, 150, min, max)).Append("</div>");
    }

    private static void Meta(StringBuilder sb, string label, string value)
    {
        sb.Append("<div><span>").Append(WebUtility.HtmlEncode(label)).Append("</span><b>").Append(WebUtility.HtmlEncode(value)).Append("</b></div>");
    }

    private static void Stat(StringBuilder sb, string label, string value, string cls)
    {
        sb.Append("<div class=\"stat ").Append(cls).Append("\"><div class=\"v\">").Append(WebUtility.HtmlEncode(value)).Append("</div><div class=\"l\">").Append(WebUtility.HtmlEncode(label)).Append("</div></div>");
    }

    private static void Kv(StringBuilder sb, string key, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        sb.Append("<tr><th>").Append(WebUtility.HtmlEncode(key)).Append("</th><td>").Append(WebUtility.HtmlEncode(value)).Append("</td></tr>");
    }

    private static string F(double? v, string format = "0.##") => v.HasValue && double.IsFinite(v.Value) ? v.Value.ToString(format, CultureInfo.InvariantCulture) : "—";

    private const string Css = """
        *{box-sizing:border-box}
        body{margin:0;background:#0b1412;color:#e7f0ec;font-family:"Vazirmatn","Segoe UI",Tahoma,sans-serif;font-size:13.5px;line-height:1.8}
        .page{max-width:980px;margin:0 auto;padding:28px 26px 40px}
        .hero{display:flex;align-items:center;justify-content:space-between;gap:16px;padding:18px 20px;border-radius:18px;background:linear-gradient(135deg,#132420,#0f1a17);border:1px solid rgba(255,255,255,.08)}
        .brand{display:flex;align-items:center;gap:12px}
        .logo{width:44px;height:44px;border-radius:13px;display:grid;place-items:center;font-size:22px;color:#34d399;background:rgba(52,211,153,.12);border:1px solid rgba(52,211,153,.35)}
        .hero h1{margin:0;font-size:19px;letter-spacing:.5px}
        .hero p{margin:0;color:#8aa39b;font-size:12.5px}
        .status{padding:7px 14px;border-radius:999px;font-weight:700;font-size:12.5px;border:1px solid}
        .st-0{background:rgba(52,211,153,.14);color:#34d399;border-color:rgba(52,211,153,.4)}
        .st-1{background:rgba(251,191,36,.14);color:#fbbf24;border-color:rgba(251,191,36,.4)}
        .st-2{background:rgba(248,113,113,.14);color:#f87171;border-color:rgba(248,113,113,.4)}
        .st-3{background:rgba(148,163,184,.14);color:#94a3b8;border-color:rgba(148,163,184,.4)}
        .notice{margin-top:14px;padding:10px 14px;border-radius:12px;background:rgba(251,191,36,.1);border:1px solid rgba(251,191,36,.35);color:#fde68a;font-size:12.5px}
        .meta{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:10px;margin-top:14px}
        .meta div{padding:10px 12px;border-radius:12px;background:rgba(255,255,255,.035);border:1px solid rgba(255,255,255,.07)}
        .meta span{display:block;font-size:11px;color:#8aa39b}
        .meta b{font-size:12.5px;font-weight:600}
        section{margin-top:22px}
        h2{font-size:15.5px;margin:0 0 10px;color:#e7f0ec}
        h3{font-size:13.5px;margin:0 0 6px}
        h4{font-size:12px;margin:0 0 4px;color:#8aa39b}
        .card{padding:16px 18px;border-radius:16px;background:linear-gradient(160deg,#172c27,#132420);border:1px solid rgba(255,255,255,.07)}
        .summary{margin:0;font-size:14px}
        .stats{display:grid;grid-template-columns:repeat(4,1fr);gap:10px}
        .stat{padding:12px 14px;border-radius:14px;background:linear-gradient(160deg,#172c27,#132420);border:1px solid rgba(255,255,255,.07)}
        .stat .v{font-size:18px;font-weight:800;direction:ltr;text-align:start}
        .stat .l{font-size:11.5px;color:#8aa39b}
        .stat.avg .v{color:#34d399}.stat.low .v{color:#fbbf24}
        .chart{padding:12px 14px;border-radius:14px;background:rgba(0,0,0,.22);border:1px solid rgba(255,255,255,.07);margin-bottom:10px}
        .chart-grid{display:grid;grid-template-columns:1fr 1fr;gap:10px}
        .chart.small{margin-bottom:0}
        table{width:100%;border-collapse:collapse;font-size:12.5px}
        th,td{padding:8px 10px;border-bottom:1px solid rgba(255,255,255,.07);text-align:start}
        thead th{color:#8aa39b;font-weight:600;font-size:11.5px}
        table.kv th{width:190px;color:#8aa39b;font-weight:600}
        .finding{padding:14px 16px;border-radius:14px;background:linear-gradient(160deg,#172c27,#132420);border:1px solid rgba(255,255,255,.07);border-inline-start:3px solid #8aa39b;margin-bottom:10px}
        .finding.sev-1{border-inline-start-color:#38bdf8}
        .finding.sev-2{border-inline-start-color:#fbbf24}
        .finding.sev-3,.finding.sev-4{border-inline-start-color:#f87171}
        .finding-head{display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap}
        .finding-head h3{margin:0}
        .badges{display:flex;gap:6px;flex-wrap:wrap}
        .badge{padding:2px 9px;border-radius:999px;font-size:11px;font-weight:600;background:rgba(255,255,255,.07);color:#cbd5d1}
        .badge.conf-0{background:rgba(52,211,153,.15);color:#34d399}
        .badge.conf-1{background:rgba(56,189,248,.15);color:#38bdf8}
        .badge.conf-2{background:rgba(251,191,36,.15);color:#fbbf24}
        .badge.conf-3,.badge.conf-4{background:rgba(148,163,184,.15);color:#94a3b8}
        .desc{margin:8px 0;font-size:13.5px}
        .cols{display:grid;grid-template-columns:repeat(auto-fit,minmax(200px,1fr));gap:10px;margin:8px 0}
        .cols ul{margin:0;padding-inline-start:18px}
        .cols li{margin-bottom:2px;font-size:12.5px}
        .rec{padding:12px 16px;border-radius:14px;background:rgba(255,255,255,.03);border:1px solid rgba(255,255,255,.07);margin-bottom:8px}
        .rec p{margin:3px 0;font-size:12.5px}
        .limits{padding-inline-start:18px;color:#cbd5d1}
        .muted{color:#8aa39b}
        footer{margin-top:28px;padding-top:14px;border-top:1px solid rgba(255,255,255,.08);color:#5f7a72;font-size:11.5px;text-align:center}
        @media print{body{background:#fff;color:#111}.hero,.card,.stat,.finding,.rec,.chart,.meta div{background:#fff;border-color:#ddd}.hero p,.meta span,.stat .l,th,footer{color:#555}.badge{background:#eee;color:#222}}
        """;
}
