namespace SagaControlPlane.Abstractions.Models;

/// <summary>
/// Lightweight DTO for listing sagas on the dashboard.
/// Avoids exposing the full grain state over the API.
/// </summary>
[GenerateSerializer, Immutable]
public sealed record SagaSummaryDto
{
    [Id(0)] public required string OrderId { get; init; }
    [Id(1)] public required SagaStatus Status { get; init; }
    [Id(2)] public required decimal Amount { get; init; }
    [Id(3)] public string? ProductId { get; init; }
    [Id(4)] public int Quantity { get; init; }
    [Id(5)] public string? ErrorMessage { get; init; }
    [Id(6)] public string? FailedStep { get; init; }
    [Id(7)] public required DateTime CreatedAt { get; init; }
    [Id(8)] public required DateTime UpdatedAt { get; init; }
    [Id(9)] public List<SagaStepRecord> Steps { get; init; } = [];
}
