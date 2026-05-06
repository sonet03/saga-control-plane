namespace SagaControlPlane.Abstractions.Models;

/// <summary>
/// DTO for creating a new order saga via the API.
/// </summary>
[GenerateSerializer, Immutable]
public sealed record OrderRequest
{
    [Id(0)] public required string OrderId { get; init; }
    [Id(1)] public required decimal Amount { get; init; }
    [Id(2)] public required string ProductId { get; init; }
    [Id(3)] public required int Quantity { get; init; }
}
