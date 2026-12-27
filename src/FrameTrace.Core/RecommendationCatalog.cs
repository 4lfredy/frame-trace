using FrameTrace.Domain;

namespace FrameTrace.Core;

/// <summary>Catalog of safe, evidence-linked recommendations. None of them modifies the system automatically.</summary>
public static class RecommendationCatalog
{
    public static Recommendation Background() => new()
    {
        Id = "rec.background",
        Category = FindingCategory.Cpu,
        Priority = Severity.Medium,
        TitleKey = TextKeys.RecBackgroundTitle,
        WhyKey = TextKeys.RecBackgroundWhy,
        CheckKey = TextKeys.RecBackgroundCheck,
        ConfirmationKey = TextKeys.RecBackgroundConfirm,
        EvidenceKeys = { TextKeys.EvCpuAvg, TextKeys.EvCpuCoreMax, TextKeys.EvDiskActive },
    };

    public static Recommendation Thermal() => new()
    {
        Id = "rec.thermal",
        Category = FindingCategory.Thermal,
        Priority = Severity.Medium,
        TitleKey = TextKeys.RecThermalTitle,
        WhyKey = TextKeys.RecThermalWhy,
        CheckKey = TextKeys.RecThermalCheck,
        ConfirmationKey = TextKeys.RecThermalConfirm,
        EvidenceKeys = { TextKeys.EvCpuTemp, TextKeys.EvGpuTemp, TextKeys.EvCpuFreqDrop, TextKeys.EvGpuClockDrop },
    };

    public static Recommendation Baseline() => new()
    {
        Id = "rec.baseline",
        Category = FindingCategory.FramePacing,
        Priority = Severity.Low,
        TitleKey = TextKeys.RecBaselineTitle,
        WhyKey = TextKeys.RecBaselineWhy,
        CheckKey = TextKeys.RecBaselineCheck,
        ConfirmationKey = TextKeys.RecBaselineConfirm,
        EvidenceKeys = { TextKeys.EvFpsAvg, TextKeys.EvFpsLow },
    };

    public static Recommendation Graphics() => new()
    {
        Id = "rec.graphics",
        Category = FindingCategory.Gpu,
        Priority = Severity.Low,
        TitleKey = TextKeys.RecGraphicsTitle,
        WhyKey = TextKeys.RecGraphicsWhy,
        CheckKey = TextKeys.RecGraphicsCheck,
        ConfirmationKey = TextKeys.RecGraphicsConfirm,
        EvidenceKeys = { TextKeys.EvGpuAvg, TextKeys.EvGpuBusy },
    };

    public static Recommendation Memory() => new()
    {
        Id = "rec.memory",
        Category = FindingCategory.Memory,
        Priority = Severity.Medium,
        TitleKey = TextKeys.RecMemoryTitle,
        WhyKey = TextKeys.RecMemoryWhy,
        CheckKey = TextKeys.RecMemoryCheck,
        ConfirmationKey = TextKeys.RecMemoryConfirm,
        EvidenceKeys = { TextKeys.EvRamUsed, TextKeys.EvRamAvail, TextKeys.EvCommit },
    };

    public static Recommendation Storage() => new()
    {
        Id = "rec.storage",
        Category = FindingCategory.Storage,
        Priority = Severity.Low,
        TitleKey = TextKeys.RecStorageTitle,
        WhyKey = TextKeys.RecStorageWhy,
        CheckKey = TextKeys.RecStorageCheck,
        ConfirmationKey = TextKeys.RecStorageConfirm,
        EvidenceKeys = { TextKeys.EvDiskActive },
    };

    public static Recommendation Network() => new()
    {
        Id = "rec.network",
        Category = FindingCategory.Network,
        Priority = Severity.Low,
        TitleKey = TextKeys.RecNetworkTitle,
        WhyKey = TextKeys.RecNetworkWhy,
        CheckKey = TextKeys.RecNetworkCheck,
        ConfirmationKey = TextKeys.RecNetworkConfirm,
        EvidenceKeys = { TextKeys.EvNetLoss, TextKeys.EvNetJitter, TextKeys.EvNetRtt },
    };

    public static Recommendation Driver() => new()
    {
        Id = "rec.driver",
        Category = FindingCategory.Gpu,
        Priority = Severity.Low,
        TitleKey = TextKeys.RecDriverTitle,
        WhyKey = TextKeys.RecDriverWhy,
        CheckKey = TextKeys.RecDriverCheck,
        ConfirmationKey = TextKeys.RecDriverConfirm,
        EvidenceKeys = { TextKeys.EvPacing },
    };

    public static Recommendation CaptureLonger() => new()
    {
        Id = "rec.capture_longer",
        Category = FindingCategory.DataQuality,
        Priority = Severity.Medium,
        TitleKey = TextKeys.RecCaptureLongerTitle,
        WhyKey = TextKeys.RecCaptureLongerWhy,
        CheckKey = TextKeys.RecCaptureLongerCheck,
        ConfirmationKey = TextKeys.RecCaptureLongerConfirm,
        EvidenceKeys = { TextKeys.EvFrameCount, TextKeys.EvDuration },
    };

    public static Recommendation Verify() => new()
    {
        Id = "rec.verify",
        Category = FindingCategory.FramePacing,
        Priority = Severity.Low,
        TitleKey = TextKeys.RecVerifyTitle,
        WhyKey = TextKeys.RecVerifyWhy,
        CheckKey = TextKeys.RecVerifyCheck,
        ConfirmationKey = TextKeys.RecVerifyConfirm,
        EvidenceKeys = { TextKeys.EvStutterCount },
    };
}
