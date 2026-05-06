using Microsoft.Extensions.Logging;
using Orleans.Runtime;
using SagaControlPlane.Abstractions.Grains;

namespace SagaControlPlane.Grains;

/// <summary>
/// Persistent state for the Payment grain.
/// Tracks whether payment has been processed/refunded for idempotency.
/// </summary>
[GenerateSerializer]
public sealed class PaymentState
{
    [Id(0)] public string OrderId { get; set; } = string.Empty;
    [Id(1)] public decimal Amount { get; set; }
    [Id(2)] public bool IsProcessed { get; set; }
    [Id(3)] public bool IsRefunded { get; set; }
    [Id(4)] public DateTime? ProcessedAt { get; set; }
    [Id(5)] public DateTime? RefundedAt { get; set; }
}

/// <summary>
/// Simulates a payment service. In this PoC:
///   - ProcessPayment() always succeeds
///   - RefundPayment() always succeeds (compensating transaction)
/// 
/// Uses [PersistentState] with in-memory storage for state tracking.
/// </summary>
public class PaymentGrain : Grain, IPaymentGrain
{
    private readonly IPersistentState<PaymentState> _state;
    private readonly ILogger<PaymentGrain> _logger;

    public PaymentGrain(
        [PersistentState("payment", "sagaStore")] IPersistentState<PaymentState> state,
        ILogger<PaymentGrain> logger)
    {
        _state = state;
        _logger = logger;
    }

    /// <summary>
    /// Processes payment for the order. Idempotent — returns true if already processed.
    /// </summary>
    public async Task<bool> ProcessPayment(string orderId, decimal amount)
    {
        if (_state.State.IsProcessed)
        {
            _logger.LogWarning("Payment for order {OrderId} already processed — idempotent return", orderId);
            return true;
        }

        // Simulate payment processing (always succeeds in PoC)
        _state.State.OrderId = orderId;
        _state.State.Amount = amount;
        _state.State.IsProcessed = true;
        _state.State.ProcessedAt = DateTime.UtcNow;
        await _state.WriteStateAsync();

        _logger.LogInformation("💳 Payment processed for order {OrderId}: {Amount:C}", orderId, amount);
        return true;
    }

    /// <summary>
    /// Compensating transaction: refunds the payment.
    /// Only meaningful if payment was previously processed.
    /// </summary>
    public async Task<bool> RefundPayment(string orderId)
    {
        if (_state.State.IsRefunded)
        {
            _logger.LogWarning("Payment for order {OrderId} already refunded — idempotent return", orderId);
            return true;
        }

        if (!_state.State.IsProcessed)
        {
            _logger.LogWarning("Cannot refund order {OrderId} — payment was never processed", orderId);
            return false;
        }

        // Simulate refund (always succeeds in PoC)
        _state.State.IsRefunded = true;
        _state.State.RefundedAt = DateTime.UtcNow;
        await _state.WriteStateAsync();

        _logger.LogInformation("💳 Payment REFUNDED for order {OrderId}: {Amount:C}", 
            orderId, _state.State.Amount);
        return true;
    }
}
