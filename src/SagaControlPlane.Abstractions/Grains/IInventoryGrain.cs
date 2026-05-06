namespace SagaControlPlane.Abstractions.Grains;

/// <summary>
/// Simulates an inventory service as an Orleans Grain.
/// Keyed by OrderId (string).
/// 
/// HEURISTIC FAILURE: If the orderId contains "fail-stock",
/// UpdateStock() will throw to simulate a downstream failure.
/// </summary>
public interface IInventoryGrain : IGrainWithStringKey
{
    /// <summary>
    /// Deduct stock for the order. Throws if orderId contains "fail-stock".
    /// </summary>
    Task<bool> UpdateStock(string orderId, string productId, int quantity);

    /// <summary>
    /// Compensating transaction — restores previously deducted stock.
    /// </summary>
    Task<bool> RestoreStock(string orderId);
}
