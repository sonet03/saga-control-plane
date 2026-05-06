namespace SagaControlPlane.Abstractions.Grains;

/// <summary>
/// Simulates a payment service as an Orleans Grain.
/// Keyed by OrderId (string).
/// </summary>
public interface IPaymentGrain : IGrainWithStringKey
{
    /// <summary>
    /// Process payment for the given order. Always succeeds in this PoC.
    /// </summary>
    Task<bool> ProcessPayment(string orderId, decimal amount);

    /// <summary>
    /// Compensating transaction — refunds the payment.
    /// Called during manual compensation flow.
    /// </summary>
    Task<bool> RefundPayment(string orderId);
}
