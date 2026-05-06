namespace SagaControlPlane.Abstractions.Models;

/// <summary>
/// Captures details about a heuristic failure that caused the saga to suspend.
/// Stored as part of the saga state for operator review.
/// </summary>
[GenerateSerializer, Immutable]
public sealed record ErrorPayload
{
    [Id(0)] public required string FailedStep { get; init; }
    [Id(1)] public required string ErrorMessage { get; init; }
    [Id(2)] public required DateTime Timestamp { get; init; }
    [Id(3)] public string? ExceptionType { get; init; }
    [Id(4)] public string? StackTrace { get; init; }
}
