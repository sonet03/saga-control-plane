using SagaControlPlane.Abstractions.Grains;
using SagaControlPlane.Abstractions.Models;

// ═══════════════════════════════════════════════════════════════════
//  SagaControlPlane.Silo — Orleans Host + Minimal API Gateway
//  
//  This is the single entry point that:
//    1. Hosts the Orleans Silo (in-process, localhost clustering)
//    2. Exposes HTTP Minimal API endpoints for the Blazor frontend
//    3. Serves the Blazor WebAssembly static files
// ═══════════════════════════════════════════════════════════════════

var builder = WebApplication.CreateBuilder(args);

// ── Orleans Silo Configuration ──────────────────────────────────
builder.UseOrleans(silo =>
{
    // Localhost clustering for PoC (single-node dev cluster)
    silo.UseLocalhostClustering();

    // In-memory grain storage — data is ephemeral (lost on restart)
    silo.AddMemoryGrainStorage("sagaStore");
});

// ── CORS (allow Blazor WASM in dev) ─────────────────────────────
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseCors();

// ── Serve Blazor WebAssembly static files ───────────────────────
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

// ═══════════════════════════════════════════════════════════════════
//  Minimal API Endpoints
// ═══════════════════════════════════════════════════════════════════

var api = app.MapGroup("/api");

// ── GET /api/sagas — List all sagas ─────────────────────────────
api.MapGet("/sagas", async (IGrainFactory grainFactory) =>
{
    // Fan-out: get all saga IDs from the registry, then fetch each saga's state
    var registry = grainFactory.GetGrain<ISagaRegistryGrain>("global");
    var sagaIds = await registry.GetAllSagaIds();

    var sagas = new List<SagaSummaryDto>();
    foreach (var id in sagaIds)
    {
        var orchestrator = grainFactory.GetGrain<IOrderOrchestratorGrain>(id);
        var state = await orchestrator.GetState();
        sagas.Add(state);
    }

    // Return sorted: Suspended first, then by most recent
    return Results.Ok(sagas
        .OrderByDescending(s => s.Status == SagaStatus.Suspended)
        .ThenByDescending(s => s.UpdatedAt)
        .ToList());
})
.WithName("GetAllSagas");

// ── GET /api/sagas/{orderId} — Get single saga state ────────────
api.MapGet("/sagas/{orderId}", async (string orderId, IGrainFactory grainFactory) =>
{
    var orchestrator = grainFactory.GetGrain<IOrderOrchestratorGrain>(orderId);
    var state = await orchestrator.GetState();

    return string.IsNullOrEmpty(state.OrderId)
        ? Results.NotFound(new { error = $"Saga '{orderId}' not found" })
        : Results.Ok(state);
})
.WithName("GetSaga");

// ── POST /api/sagas — Create a new order saga ───────────────────
api.MapPost("/sagas", async (OrderRequest request, IGrainFactory grainFactory) =>
{
    var orchestrator = grainFactory.GetGrain<IOrderOrchestratorGrain>(request.OrderId);
    var result = await orchestrator.CreateOrder(request);
    return Results.Ok(result);
})
.WithName("CreateSaga");

// ── POST /api/sagas/{orderId}/compensate — Manual compensation ──
api.MapPost("/sagas/{orderId}/compensate", async (string orderId, IGrainFactory grainFactory) =>
{
    var orchestrator = grainFactory.GetGrain<IOrderOrchestratorGrain>(orderId);
    var result = await orchestrator.Compensate();
    return Results.Ok(result);
})
.WithName("CompensateSaga");

// ── Blazor WASM fallback routing ────────────────────────────────
app.MapFallbackToFile("index.html");

app.Run();
