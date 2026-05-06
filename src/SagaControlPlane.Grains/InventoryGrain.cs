using Microsoft.Extensions.Logging;
using Orleans.Runtime;
using SagaControlPlane.Abstractions.Grains;

namespace SagaControlPlane.Grains;

/// <summary>
/// Persistent state for the Inventory grain.
/// </summary>
[GenerateSerializer]
public sealed class InventoryState
{
    [Id(0)] public string OrderId { get; set; } = string.Empty;
    [Id(1)] public string ProductId { get; set; } = string.Empty;
    [Id(2)] public int Quantity { get; set; }
    [Id(3)] public bool IsDeducted { get; set; }
    [Id(4)] public bool IsRestored { get; set; }
}

/// <summary>
/// Simulates an inventory/stock service.
/// 
/// ╔═══════════════════════════════════════════════════════════════════╗
/// ║  HEURISTIC FAILURE TRIGGER:                                      ║
/// ║  If the orderId contains "fail-stock", UpdateStock() will throw  ║
/// ║  an InvalidOperationException to simulate a downstream failure.  ║
/// ║  This is the trigger for the Suspended state in the FSM.         ║
/// ╚═══════════════════════════════════════════════════════════════════╝
/// </summary>
public class InventoryGrain : Grain, IInventoryGrain
{
    private readonly IPersistentState<InventoryState> _state;
    private readonly ILogger<InventoryGrain> _logger;

    public InventoryGrain(
        [PersistentState("inventory", "sagaStore")] IPersistentState<InventoryState> state,
        ILogger<InventoryGrain> logger)
    {
        _state = state;
        _logger = logger;
    }

    /// <summary>
    /// Deducts stock for the given order.
    /// THROWS if orderId contains "fail-stock" — this simulates a heuristic failure.
    /// </summary>
    public async Task<bool> UpdateStock(string orderId, string productId, int quantity)
    {
        // ══════════════════════════════════════════════════
        // ► HEURISTIC FAILURE SIMULATION
        // If the OrderId contains "fail-stock", we throw to
        // simulate an infrastructure/downstream failure that
        // the orchestrator cannot automatically resolve.
        // ══════════════════════════════════════════════════
        if (orderId.Contains("fail-stock", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogError(
                "📦 HEURISTIC FAILURE: Stock update FAILED for order {OrderId} " +
                "(simulated failure triggered by 'fail-stock' in OrderId)", orderId);

            throw new InvalidOperationException(
                $"Heuristic failure: inventory service encountered an unrecoverable error " +
                $"while updating stock for order '{orderId}'. " +
                $"Product: {productId}, Quantity: {quantity}. " +
                $"The downstream inventory system returned an inconsistent state. " +
                $"Manual review required.");
        }

        if (_state.State.IsDeducted)
        {
            _logger.LogWarning("Stock for order {OrderId} already deducted — idempotent return", orderId);
            return true;
        }

        // Simulate successful stock deduction
        _state.State.OrderId = orderId;
        _state.State.ProductId = productId;
        _state.State.Quantity = quantity;
        _state.State.IsDeducted = true;
        await _state.WriteStateAsync();

        _logger.LogInformation("📦 Stock updated for order {OrderId}: Product={ProductId}, Qty={Quantity}",
            orderId, productId, quantity);
        return true;
    }

    /// <summary>
    /// Compensating transaction: restores previously deducted stock.
    /// </summary>
    public async Task<bool> RestoreStock(string orderId)
    {
        if (_state.State.IsRestored)
        {
            _logger.LogWarning("Stock for order {OrderId} already restored — idempotent return", orderId);
            return true;
        }

        _state.State.IsRestored = true;
        await _state.WriteStateAsync();

        _logger.LogInformation("📦 Stock RESTORED for order {OrderId}: Product={ProductId}, Qty={Quantity}",
            orderId, _state.State.ProductId, _state.State.Quantity);
        return true;
    }
}
