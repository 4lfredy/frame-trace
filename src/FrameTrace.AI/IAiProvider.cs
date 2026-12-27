using FrameTrace.Domain;

namespace FrameTrace.AI;

public sealed record AiExplanationRequest
{
    public string SystemPrompt { get; init; } = "";
    public string UserPrompt { get; init; } = "";
}

/// <summary>Contract for optional AI explanation providers. Implementations must never receive raw system access.</summary>
public interface IAiProvider
{
    string Name { get; }
    Task<AiExplanationResult> ExplainAsync(AiExplanationRequest request, CancellationToken ct = default);
}
