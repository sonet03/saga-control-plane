using SagaControlPlane.Abstractions.Models;

namespace SagaControlPlane.Abstractions.Grains;

/// <summary>
/// The Saga Orchestrator — manages the FSM lifecycle for a single order.
/// Keyed by OrderId (string).
/// 
/// Responsibilities:
///   1. Coordinate the multi-step saga (Payment → Inventory)
///   2. Transition to Suspended on heuristic failure (NO auto-rollback)
///   3. Execute compensating transactions on manual operator command
/// </summary>
public interface IOrderOrchestratorGrain : IGrainWithStringKey
{
    /// <summary>
    /// Initiates the order saga. Executes Payment → Inventory steps.
    /// On heuristic failure, transitions to Suspended state.
    /// </summary>
    Task<SagaSummaryDto> CreateOrder(OrderRequest request);

    /// <summary>
    /// Manually triggered compensation (Interactive Recovery).
    /// Only valid from Suspended state → Compensating → Compensated.
    /// </summary>
    Task<SagaSummaryDto> Compensate();

    /// <summary>
    /// Returns the current saga state as a summary DTO.
    /// </summary>
    Task<SagaSummaryDto> GetState();
}
