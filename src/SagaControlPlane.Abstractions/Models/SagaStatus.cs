namespace SagaControlPlane.Abstractions.Models;

/// <summary>
/// Finite State Machine (FSM) states for the Order Saga.
/// 
/// State transitions:
///   [*] ──► Pending ──► PaymentProcessed ──► Completed
///                │                │
///                ▼                ▼
///             Aborted         Suspended ──► Compensating ──► Compensated
///                                                    │
///                                                    ▼
///                                                 Aborted
/// </summary>
public enum SagaStatus
{
    /// <summary>Initial state — order received, saga started.</summary>
    Pending = 0,

    /// <summary>Payment step completed successfully.</summary>
    PaymentProcessed = 1,

    /// <summary>All steps completed — saga finalized.</summary>
    Completed = 2,

    /// <summary>
    /// Heuristic failure state (S_susp) — a downstream step failed
    /// but we do NOT auto-rollback. Requires manual operator intervention.
    /// </summary>
    Suspended = 3,

    /// <summary>Compensating transactions are in progress.</summary>
    Compensating = 4,

    /// <summary>All compensating transactions completed successfully.</summary>
    Compensated = 5,

    /// <summary>Terminal failure state — unrecoverable or compensation complete.</summary>
    Aborted = 6
}
