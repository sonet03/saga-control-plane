using Microsoft.Extensions.Logging;
using Orleans.Runtime;
using SagaControlPlane.Abstractions.Grains;

namespace SagaControlPlane.Grains;

/// <summary>
/// Persistent state for the Saga Registry — a simple set of OrderIds.
/// </summary>
[GenerateSerializer]
public sealed class SagaRegistryState
{
    [Id(0)] public HashSet<string> SagaIds { get; set; } = [];
}

/// <summary>
/// Singleton grain (key: "global") that maintains a registry of all saga OrderIds.
/// This enables the dashboard to list all sagas without scanning the grain directory.
/// 
/// In a production system, this would be backed by a database query.
/// For this PoC, the in-memory set is sufficient.
/// </summary>
public class SagaRegistryGrain : Grain, ISagaRegistryGrain
{
    private readonly IPersistentState<SagaRegistryState> _state;
    private readonly ILogger<SagaRegistryGrain> _logger;

    public SagaRegistryGrain(
        [PersistentState("registry", "sagaStore")] IPersistentState<SagaRegistryState> state,
        ILogger<SagaRegistryGrain> logger)
    {
        _state = state;
        _logger = logger;
    }

    public async Task Register(string orderId)
    {
        if (_state.State.SagaIds.Add(orderId))
        {
            await _state.WriteStateAsync();
            _logger.LogInformation("📋 Saga registered: {OrderId} (total: {Count})", 
                orderId, _state.State.SagaIds.Count);
        }
    }

    public async Task Unregister(string orderId)
    {
        if (_state.State.SagaIds.Remove(orderId))
        {
            await _state.WriteStateAsync();
            _logger.LogInformation("📋 Saga unregistered: {OrderId} (total: {Count})", 
                orderId, _state.State.SagaIds.Count);
        }
    }

    public Task<List<string>> GetAllSagaIds()
    {
        return Task.FromResult(_state.State.SagaIds.ToList());
    }
}
