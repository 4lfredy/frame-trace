namespace FrameTrace.Domain;

public enum ConfidenceLevel
{
    ConfirmedObservation = 0,
    HighConfidence = 1,
    ModerateHypothesis = 2,
    LowConfidence = 3,
    InsufficientEvidence = 4,
}

public enum Severity
{
    Info = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4,
}

public enum SystemStatus
{
    Normal = 0,
    PotentialIssue = 1,
    PerformanceInstability = 2,
    InsufficientData = 3,
}

public enum FindingCategory
{
    FramePacing = 0,
    Cpu = 1,
    Gpu = 2,
    Memory = 3,
    Storage = 4,
    Thermal = 5,
    Network = 6,
    DataQuality = 7,
}

public enum StutterKind
{
    IsolatedSpike = 0,
    RepeatedSpikes = 1,
    LongFreeze = 2,
    PacingInstability = 3,
    PerformanceDegradation = 4,
}

public enum CaptureMode
{
    PresentMon = 0,
    Synthetic = 1,
}

public enum Language
{
    Persian = 0,
    English = 1,
}

public enum AiRole
{
    User = 0,
    Assistant = 1,
    System = 2,
}
