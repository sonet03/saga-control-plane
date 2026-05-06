using System.Net.Http.Json;
using SagaControlPlane.Abstractions.Models;

namespace SagaControlPlane.Client.Services;

/// <summary>
/// Strongly-typed HTTP client for communicating with the Orleans Silo API.
/// Abstracts all API calls behind clean async methods.
/// </summary>
public class SagaApiClient
{
    private readonly HttpClient _http;

    public SagaApiClient(HttpClient http)
    {
        _http = http;
    }

    /// <summary>Fetch all sagas from the Silo.</summary>
    public async Task<List<SagaSummaryDto>> GetAllSagasAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<List<SagaSummaryDto>>("/api/sagas") ?? [];
        }
        catch (HttpRequestException)
        {
            return [];
        }
    }

    /// <summary>Fetch a single saga by OrderId.</summary>
    public async Task<SagaSummaryDto?> GetSagaAsync(string orderId)
    {
        try
        {
            return await _http.GetFromJsonAsync<SagaSummaryDto>($"/api/sagas/{orderId}");
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    /// <summary>Create a new order saga.</summary>
    public async Task<SagaSummaryDto?> CreateOrderAsync(OrderRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/sagas", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SagaSummaryDto>();
    }

    /// <summary>Trigger manual compensation for a suspended saga.</summary>
    public async Task<SagaSummaryDto?> CompensateAsync(string orderId)
    {
        var response = await _http.PostAsync($"/api/sagas/{orderId}/compensate", null);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SagaSummaryDto>();
    }
}
