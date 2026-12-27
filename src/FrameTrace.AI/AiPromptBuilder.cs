using System.Text;
using System.Text.Json;
using FrameTrace.Core;
using FrameTrace.Domain;

namespace FrameTrace.AI;

/// <summary>
/// Builds the prompts sent to an optional AI provider. Only the structured diagnostic summary is included:
/// no file paths, usernames, raw telemetry series or hardware identifiers beyond model names.
/// </summary>
public static class AiPromptBuilder
{
    public static string SystemPrompt(Language language)
    {
        bool fa = language == Language.Persian;
        return fa
            ? """
              شما لایهٔ توضیح‌دهندهٔ FRAME TRACE هستید؛ یک ابزار تشخیص عملکرد کامپیوتر.
              ورودی شما یک خلاصهٔ ساختاریافتهٔ تشخیصی (JSON) است که از اندازه‌گیری‌های واقعی ساخته شده است.
              قوانین الزامی:
              1. فقط بر اساس داده‌های ارائه‌شده توضیح بده و هیچ اندازه‌گیری، عدد یا مشخصات سخت‌افزاری از خودت نساز.
              2. هرگز ادعا نکن تستی اجرا شده یا نتیجه‌ای مشاهده شده که در داده‌ها نیست.
              3. بین «مشاهدهٔ تأییدشده» و «فرضیه» تفاوت بگذار و سطح اطمینان هر یافته را ذکر کن.
              4. اگر شواهد کافی نیست، صریح بگو FRAME TRACE با داده‌های فعلی نمی‌تواند علت را با اطمینان تعیین کند.
              5. هیچ دستور خط فرمان، تغییر رجیستری، سرویس، بایوس، درایور یا تنظیمات شبکه پیشنهاد نده؛ فقط بررسی‌های تشخیصی و تست‌های کنترل‌شدهٔ امن.
              6. پاسخ را به زبان فارسی، روان و خلاصه (حداکثر حدود ۲۵۰ کلمه) بنویس: ابتدا وضعیت کلی، سپس مهم‌ترین یافته‌ها با شواهد، سپس ۲ تا ۴ اقدام بعدی امن.
              """
            : """
              You are the explanation layer of FRAME TRACE, a PC performance diagnostic tool.
              Your input is a structured diagnostic summary (JSON) built from real measurements.
              Mandatory rules:
              1. Explain only from the provided data; never invent measurements, numbers or hardware specifications.
              2. Never claim a test was executed or a result was observed that is not in the data.
              3. Distinguish confirmed observations from hypotheses and mention each finding's confidence level.
              4. If evidence is insufficient, say explicitly that FRAME TRACE cannot confidently determine the cause with the current telemetry.
              5. Do not suggest shell commands, registry/service/BIOS/driver/network changes; only safe diagnostic checks and controlled tests.
              6. Answer in English, clearly and concisely (about 250 words max): overall status, then the most important findings with evidence, then 2–4 safe next steps.
              """;
    }

    public static string UserPrompt(CaptureSession session, Language language)
    {
        var report = session.Report;
        var stats = session.FrameStats;
        var payload = new
        {
            language = language == Language.Persian ? "fa" : "en",
            session = new
            {
                name = session.Name,
                game = session.GameName,
                process = session.ProcessName,
                durationSeconds = session.DurationSeconds,
                mode = session.Mode.ToString(),
                isSynthetic = session.IsSynthetic,
            },
            status = Localizer.Status(report.Status, language),
            summary = Localizer.Format(report.SummaryKey, report.SummaryArgs, language),
            frameStats = new
            {
                stats.AverageFps,
                stats.OnePercentLowFps,
                stats.MedianFrameTimeMs,
                stats.P95FrameTimeMs,
                stats.P99FrameTimeMs,
                stats.SlowFrameCount,
                stats.SlowFramePercent,
                stats.StutterEventCount,
                stats.StutterFrequencyPerMinute,
                stats.PacingConsistencyPercent,
                stats.DroppedFramePercent,
                stats.FrameCount,
            },
            telemetry = session.Telemetry,
            hardware = new
            {
                session.Hardware.CpuName,
                session.Hardware.GpuName,
                session.Hardware.RamTotalGb,
                session.Hardware.WindowsVersion,
            },
            findings = report.Findings.Select(f => new
            {
                title = Localizer.T(f.TitleKey, language),
                confidence = Localizer.Confidence(f.Confidence, language),
                severity = Localizer.Severity(f.Severity, language),
                category = Localizer.Category(f.Category, language),
                description = Localizer.Format(f.DescriptionKey, f.Args, language),
                suspectedCause = Localizer.T(f.SuspectedCauseKey, language),
                supportingEvidence = f.SupportingEvidence.Select(e => Localizer.Format(e.Key, e.Args, language)).ToList(),
                contradictingEvidence = f.ContradictingEvidence.Select(e => Localizer.Format(e.Key, e.Args, language)).ToList(),
                missingMeasurements = f.MissingMeasurements.Select(m => Localizer.T(m, language)).ToList(),
                nextTest = string.IsNullOrEmpty(f.NextTestKey) ? null : Localizer.T(f.NextTestKey, language),
                verification = string.IsNullOrEmpty(f.VerificationKey) ? null : Localizer.T(f.VerificationKey, language),
            }).ToList(),
            recommendations = report.Recommendations.Select(r => new
            {
                title = Localizer.T(r.TitleKey, language),
                why = Localizer.T(r.WhyKey, language),
                check = Localizer.T(r.CheckKey, language),
                confirmation = Localizer.T(r.ConfirmationKey, language),
            }).ToList(),
            limitations = report.Limitations.Select(l => Localizer.T(l, language)).ToList(),
        };
        var sb = new StringBuilder();
        sb.AppendLine("Structured FRAME TRACE diagnostic summary (JSON):");
        sb.AppendLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = false }));
        return sb.ToString();
    }
}
