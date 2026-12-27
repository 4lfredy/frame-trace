using System.Text.Json;
using FrameTrace.Domain;
using FrameTrace.Reporting;

namespace FrameTrace.Core.Tests;

public class ReportExporterTests
{
    private static CaptureSession BuildSession()
    {
        var capture = SyntheticCaptureGenerator.Generate(SyntheticScenario.CpuBoundStutter, 30, seed: 321);
        return SessionBuilder.Build(new SessionBuildRequest
        {
            Name = "Report test",
            GameName = capture.GameName,
            ProcessName = capture.ProcessName,
            StartedAt = capture.StartedAt,
            EndedAt = capture.StartedAt.AddSeconds(30),
            Mode = CaptureMode.Synthetic,
            IsSynthetic = true,
            Frames = capture.Frames,
            Telemetry = capture.Telemetry,
            Hardware = new HardwareInfo { CpuName = "Test CPU", GpuName = "Test GPU", RamTotalGb = 32, WindowsVersion = "Windows 10" },
            RawCsvPath = @"C:\Users\someone\AppData\Local\FrameTrace\captures\raw.csv",
        });
    }

    [Fact]
    public void Html_Persian_IsRtlAndSelfContained()
    {
        var session = BuildSession();
        string html = ReportExporter.ToHtml(session, Language.Persian);

        Assert.Contains("lang=\"fa\"", html);
        Assert.Contains("dir=\"rtl\"", html);
        Assert.Contains("<svg", html);
        Assert.Contains("FRAME TRACE", html);
        Assert.Contains(Localizer.Status(session.Report.Status, Language.Persian), html);
        Assert.Contains(Localizer.T(TextKeys.ReportSyntheticNotice, Language.Persian), html);
    }

    [Fact]
    public void Html_English_IsLtr()
    {
        var session = BuildSession();
        string html = ReportExporter.ToHtml(session, Language.English);

        Assert.Contains("lang=\"en\"", html);
        Assert.Contains("dir=\"ltr\"", html);
        Assert.Contains(Localizer.T(TextKeys.ReportSyntheticNotice, Language.English), html);
        Assert.DoesNotContain("lang=\"fa\"", html);
    }

    [Fact]
    public void Html_ContainsFindingsAndRecommendations()
    {
        var session = BuildSession();
        string html = ReportExporter.ToHtml(session, Language.English);

        foreach (var finding in session.Report.Findings)
        {
            string title = Localizer.T(finding.TitleKey, Language.English);
            Assert.Contains(System.Net.WebUtility.HtmlEncode(title), html);
        }
        Assert.Contains(Localizer.T(TextKeys.ReportLimitations, Language.English), html);
    }

    [Fact]
    public void Html_NeverContainsPersonalPathsOrRawCsvPath()
    {
        var session = BuildSession();
        foreach (var lang in new[] { Language.Persian, Language.English })
        {
            string html = ReportExporter.ToHtml(session, lang);
            Assert.DoesNotContain("C:\\Users", html);
            Assert.DoesNotContain("AppData", html);
            Assert.DoesNotContain("raw.csv", html);
            Assert.DoesNotContain(Environment.UserName, html, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Json_IsValidAndExcludesRawCsvPath()
    {
        var session = BuildSession();
        string json = ReportExporter.ToJson(session);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal("Report test", root.GetProperty("name").GetString());
        Assert.True(root.GetProperty("isSynthetic").GetBoolean());
        Assert.True(root.TryGetProperty("frameStats", out _));
        Assert.True(root.TryGetProperty("report", out var report));
        Assert.True(report.GetProperty("findings").GetArrayLength() > 0);
        Assert.False(root.TryGetProperty("rawCsvPath", out _));
        Assert.DoesNotContain("C:\\\\Users", json);
        Assert.DoesNotContain("raw.csv", json);
    }

    [Fact]
    public void Csv_HasHeaderAndOneRowPerSeriesPoint()
    {
        var session = BuildSession();
        string csv = ReportExporter.ToCsv(session);
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.StartsWith("time_seconds,avg_fps,avg_frame_time_ms,max_frame_time_ms", lines[0]);
        Assert.Equal(session.FrameSeries.Count + 1, lines.Length);
        Assert.All(lines.Skip(1), l => Assert.Equal(10, l.Split(',').Length));
    }

    [Fact]
    public void Csv_UsesInvariantDecimalSeparator()
    {
        var session = BuildSession();
        string csv = ReportExporter.ToCsv(session);
        var firstRow = csv.Split('\n')[1].Split(',');
        Assert.True(double.TryParse(firstRow[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _));
    }
}
