namespace SagaControlPlane.Abstractions.Models;

/// <summary>
/// Records the outcome of a single saga step for audit trail purposes.
/// </summary>
[GenerateSerializer, Immutable]
public sealed record SagaStepRecord
{
    [Id(0)] public required string StepName { get; init; }
    [Id(1)] public required string Status { get; init; }  // "Completed", "Failed", "Compensated"
    [Id(2)] public required DateTime Timestamp { get; init; }
    [Id(3)] public string? Detail { get; init; }
}
