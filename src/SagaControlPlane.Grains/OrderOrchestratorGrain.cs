using Microsoft.Extensions.Logging;
using Orleans.Runtime;
using SagaControlPlane.Abstractions.Grains;
using SagaControlPlane.Abstractions.Models;

namespace SagaControlPlane.Grains;

/// <summary>
/// The core Saga Orchestrator implementing the FSM for an e-commerce order.
/// 
/// FSM Transitions:
///   Pending ──[Payment OK]──► PaymentProcessed ──[Stock OK]──► Completed
///   Pending ──[Payment Fail]──► Aborted
///   PaymentProcessed ──[Stock FAIL (heuristic)]──► Suspended  (NO auto-rollback!)
///   Suspended ──[Manual Compensate]──► Compensating ──[Refund OK]──► Compensated
///   Compensating ──[Refund Fail]──► Aborted
///
/// The CRITICAL design decision: on heuristic failure the orchestrator does NOT
/// automatically roll back. It enters Suspended state and waits for an operator
/// to review the error and trigger compensation manually.
/// </summary>
public class OrderOrchestratorGrain : Grain, IOrderOrchestratorGrain
{
    private readonly IPersistentState<OrderSagaState> _saga;
    private readonly IGrainFactory _grainFactory;
    private readonly ILogger<OrderOrchestratorGrain> _logger;

    public OrderOrchestratorGrain(
        [PersistentState("saga", "sagaStore")] IPersistentState<OrderSagaState> saga,
        IGrainFactory grainFactory,
        ILogger<OrderOrchestratorGrain> logger)
    {
        _saga = saga;
        _grainFactory = grainFactory;
        _logger = logger;
    }

    /// <summary>
    /// Initiates the order saga. Orchestrates: Payment → Inventory.
    /// On inventory heuristic failure → Suspended (not auto-compensated).
    /// </summary>
    public async Task<SagaSummaryDto> CreateOrder(OrderRequest request)
    {
        // Guard: prevent re-creation of an already-started saga
        if (_saga.State.Status != SagaStatus.Pending || !string.IsNullOrEmpty(_saga.State.OrderId))
        {
            _logger.LogWarning("Saga {OrderId} already exists in state {Status}", 
                _saga.State.OrderId, _saga.State.Status);
            return ToSummary();
        }

        // --- Initialize saga state ---
        _saga.State.OrderId = request.OrderId;
        _saga.State.Amount = request.Amount;
        _saga.State.ProductId = request.ProductId;
        _saga.State.Quantity = request.Quantity;
        _saga.State.CreatedAt = DateTime.UtcNow;
        _saga.State.UpdatedAt = DateTime.UtcNow;
        await _saga.WriteStateAsync();

        _logger.LogInformation("FSM [{OrderId}]: Pending — saga initialized", request.OrderId);

        // --- Step 1: Process Payment ---
        try
        {
            var paymentGrain = _grainFactory.GetGrain<IPaymentGrain>(request.OrderId);
            var paymentResult = await paymentGrain.ProcessPayment(request.OrderId, request.Amount);

            if (!paymentResult)
            {
                // Payment declined — transition directly to Aborted
                await TransitionTo(SagaStatus.Aborted, "ProcessPayment", "Payment declined");
                return ToSummary();
            }

            // FSM transition: Pending → PaymentProcessed
            RecordStep("ProcessPayment", "Completed", $"Amount: {request.Amount:C}");
            _saga.State.Status = SagaStatus.PaymentProcessed;
            _saga.State.UpdatedAt = DateTime.UtcNow;
            await _saga.WriteStateAsync();

            _logger.LogInformation("FSM [{OrderId}]: Pending → PaymentProcessed", request.OrderId);
        }
        catch (Exception ex)
        {
            // Payment exception — transition to Aborted
            await TransitionTo(SagaStatus.Aborted, "ProcessPayment", ex.Message, ex);
            return ToSummary();
        }

        // --- Step 2: Update Inventory Stock ---
        try
        {
            var inventoryGrain = _grainFactory.GetGrain<IInventoryGrain>(request.OrderId);
            var stockResult = await inventoryGrain.UpdateStock(
                request.OrderId, request.ProductId, request.Quantity);

            if (!stockResult)
            {
                // Stock update returned false — heuristic failure → SUSPEND
                await SuspendSaga("UpdateStock", "Stock update returned failure (insufficient stock)");
                return ToSummary();
            }

            // FSM transition: PaymentProcessed → Completed
            RecordStep("UpdateStock", "Completed", $"Product: {request.ProductId}, Qty: {request.Quantity}");
            _saga.State.Status = SagaStatus.Completed;
            _saga.State.UpdatedAt = DateTime.UtcNow;
            await _saga.WriteStateAsync();

            _logger.LogInformation("FSM [{OrderId}]: PaymentProcessed → Completed ✓", request.OrderId);
        }
        catch (Exception ex)
        {
            // ╔══════════════════════════════════════════════════════════════╗
            // ║  HEURISTIC FAILURE — DO NOT AUTO-COMPENSATE!               ║
            // ║  Transition to Suspended (S_susp) and save error context.  ║
            // ║  Operator must manually trigger compensation.              ║
            // ╚══════════════════════════════════════════════════════════════╝
            await SuspendSaga("UpdateStock", ex.Message, ex);
            return ToSummary();
        }

        // Register with the global saga registry
        var registry = _grainFactory.GetGrain<ISagaRegistryGrain>("global");
        await registry.Register(request.OrderId);

        return ToSummary();
    }

    /// <summary>
    /// Interactive Recovery: manually triggered compensation.
    /// FSM: Suspended → Compensating → Compensated (or Aborted on failure).
    /// </summary>
    public async Task<SagaSummaryDto> Compensate()
    {
        // Guard: compensation is only valid from Suspended state
        if (_saga.State.Status != SagaStatus.Suspended)
        {
            _logger.LogWarning(
                "Cannot compensate saga {OrderId} — current state is {Status}, expected Suspended",
                _saga.State.OrderId, _saga.State.Status);
            return ToSummary();
        }

        // FSM transition: Suspended → Compensating
        _saga.State.Status = SagaStatus.Compensating;
        _saga.State.UpdatedAt = DateTime.UtcNow;
        RecordStep("ManualCompensation", "Started", "Operator triggered compensation");
        await _saga.WriteStateAsync();

        _logger.LogInformation("FSM [{OrderId}]: Suspended → Compensating (operator-initiated)", 
            _saga.State.OrderId);

        // --- Execute compensating transactions in reverse order ---
        try
        {
            // Compensate Step 1: Refund the payment
            var paymentGrain = _grainFactory.GetGrain<IPaymentGrain>(_saga.State.OrderId);
            var refundResult = await paymentGrain.RefundPayment(_saga.State.OrderId);

            if (!refundResult)
            {
                await TransitionTo(SagaStatus.Aborted, "RefundPayment", "Refund failed");
                return ToSummary();
            }

            RecordStep("RefundPayment", "Completed", $"Refunded: {_saga.State.Amount:C}");

            // FSM transition: Compensating → Compensated
            _saga.State.Status = SagaStatus.Compensated;
            _saga.State.UpdatedAt = DateTime.UtcNow;
            await _saga.WriteStateAsync();

            _logger.LogInformation("FSM [{OrderId}]: Compensating → Compensated ✓", _saga.State.OrderId);
        }
        catch (Exception ex)
        {
            // Compensation itself failed — terminal Aborted state
            await TransitionTo(SagaStatus.Aborted, "RefundPayment", ex.Message, ex);
        }

        return ToSummary();
    }

    /// <summary>Returns the current saga state as a summary DTO.</summary>
    public Task<SagaSummaryDto> GetState() => Task.FromResult(ToSummary());

    // ─── Private Helpers ─────────────────────────────────────────────

    /// <summary>
    /// Transitions the saga to Suspended state and persists the error payload.
    /// This is the critical "no auto-rollback" path.
    /// </summary>
    private async Task SuspendSaga(string failedStep, string errorMessage, Exception? ex = null)
    {
        _saga.State.Status = SagaStatus.Suspended;
        _saga.State.ErrorPayload = new ErrorPayload
        {
            FailedStep = failedStep,
            ErrorMessage = errorMessage,
            Timestamp = DateTime.UtcNow,
            ExceptionType = ex?.GetType().Name,
            StackTrace = ex?.StackTrace
        };
        _saga.State.UpdatedAt = DateTime.UtcNow;
        RecordStep(failedStep, "Failed", errorMessage);
        await _saga.WriteStateAsync();

        // Register with registry so it appears on dashboard
        var registry = _grainFactory.GetGrain<ISagaRegistryGrain>("global");
        await registry.Register(_saga.State.OrderId);

        _logger.LogWarning(
            "FSM [{OrderId}]: → SUSPENDED (S_susp) at step '{Step}': {Error}",
            _saga.State.OrderId, failedStep, errorMessage);
    }

    /// <summary>Helper to transition to a terminal/error state.</summary>
    private async Task TransitionTo(SagaStatus status, string step, string message, Exception? ex = null)
    {
        _saga.State.Status = status;
        _saga.State.ErrorPayload ??= new ErrorPayload
        {
            FailedStep = step,
            ErrorMessage = message,
            Timestamp = DateTime.UtcNow,
            ExceptionType = ex?.GetType().Name,
            StackTrace = ex?.StackTrace
        };
        _saga.State.UpdatedAt = DateTime.UtcNow;
        RecordStep(step, "Failed", message);
        await _saga.WriteStateAsync();

        _logger.LogError("FSM [{OrderId}]: → {Status} at step '{Step}': {Error}",
            _saga.State.OrderId, status, step, message);
    }

    /// <summary>Records a step in the saga audit trail.</summary>
    private void RecordStep(string stepName, string status, string? detail = null)
    {
        _saga.State.Steps.Add(new SagaStepRecord
        {
            StepName = stepName,
            Status = status,
            Timestamp = DateTime.UtcNow,
            Detail = detail
        });
    }

    /// <summary>Maps the internal grain state to the API-facing summary DTO.</summary>
    private SagaSummaryDto ToSummary() => new()
    {
        OrderId = _saga.State.OrderId,
        Status = _saga.State.Status,
        Amount = _saga.State.Amount,
        ProductId = _saga.State.ProductId,
        Quantity = _saga.State.Quantity,
        ErrorMessage = _saga.State.ErrorPayload?.ErrorMessage,
        FailedStep = _saga.State.ErrorPayload?.FailedStep,
        CreatedAt = _saga.State.CreatedAt,
        UpdatedAt = _saga.State.UpdatedAt,
        Steps = _saga.State.Steps
    };
}
