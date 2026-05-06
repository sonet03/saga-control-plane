namespace SagaControlPlane.Abstractions.Models;

/// <summary>
/// Persistent state for the Order Orchestrator grain.
/// Represents the complete saga context including FSM state,
/// completed step records, and any error payloads.
/// </summary>
[GenerateSerializer]
public sealed class OrderSagaState
{
    [Id(0)] public string OrderId { get; set; } = string.Empty;
    [Id(1)] public SagaStatus Status { get; set; } = SagaStatus.Pending;
    [Id(2)] public decimal Amount { get; set; }
    [Id(3)] public string ProductId { get; set; } = string.Empty;
    [Id(4)] public int Quantity { get; set; }
    [Id(5)] public ErrorPayload? ErrorPayload { get; set; }
    [Id(6)] public List<SagaStepRecord> Steps { get; set; } = [];
    [Id(7)] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [Id(8)] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
