namespace SagaControlPlane.Abstractions.Grains;

/// <summary>
/// Singleton registry grain that tracks all saga OrderIds.
/// Enables listing all sagas on the dashboard without a separate database.
/// Uses a well-known key: "global".
/// </summary>
public interface ISagaRegistryGrain : IGrainWithStringKey
{
    /// <summary>Register a new saga OrderId.</summary>
    Task Register(string orderId);

    /// <summary>Remove a saga OrderId from the registry.</summary>
    Task Unregister(string orderId);

    /// <summary>Get all registered saga OrderIds.</summary>
    Task<List<string>> GetAllSagaIds();
}
