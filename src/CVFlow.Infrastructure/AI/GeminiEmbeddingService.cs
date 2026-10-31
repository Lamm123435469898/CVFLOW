using CVFlow.Application.AI;
using CVFlow.Application.AI.Exceptions;
using Microsoft.Extensions.Configuration;
using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Infrastructure.AI;

public class GeminiEmbeddingService : IEmbeddingService
{
    private readonly HttpClient _httpClient;
    private readonly string? _apiKey;

    public GeminiEmbeddingService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _apiKey = configuration["Gemini:ApiKey"];
    }

    public async Task<ReadOnlyMemory<float>> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            throw new AIConfigurationException("Gemini API Key is not configured. Missing 'Gemini:ApiKey'.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Text for embedding cannot be empty.", nameof(text));
        }

        // We avoid putting the API key in the URL to prevent logging it. We use the x-goog-api-key header.
        var url = "https://generativelanguage.googleapis.com/v1beta/models/gemini-embedding-2:embedContent";

        var requestBody = new
        {
            model = "models/gemini-embedding-2",
            content = new
            {
                parts = new[]
                {
                    new { text = text }
                }
            },
            outputDimensionality = 768
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("x-goog-api-key", _apiKey);
        request.Content = JsonContent.Create(requestBody);

        HttpResponseMessage response;
        try { response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken); }
        catch (HttpRequestException) { throw new AIEngineException("Failed to communicate with Gemini embedding API.", isTransient: true); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { throw new AIEngineException("Gemini embedding request timed out.", isTransient: true); }
        using var responseLifetime = response;
        if (!response.IsSuccessStatusCode)
            throw new AIEngineException($"Gemini embedding API returned HTTP {(int)response.StatusCode}.",
                isTransient: response.StatusCode == System.Net.HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500);

        var responseContent = await GeminiResponseReader.ReadAsync(response.Content, GeminiResponseReader.EmbeddingLimit, cancellationToken);
        
        using var jsonDoc = GeminiResponseReader.Parse(responseContent);
        var root = jsonDoc.RootElement;
        
        if (!root.TryGetProperty("embedding", out var embeddingElement) || 
            !embeddingElement.TryGetProperty("values", out var valuesArray))
        {
            throw new FormatException("Invalid response from Gemini: Missing 'embedding.values' array.");
        }

        var length = valuesArray.GetArrayLength();
        if (length != 768)
        {
            throw new InvalidOperationException($"Invalid embedding dimension: Expected exactly 768, but received {length}.");
        }

        var floatArray = new float[768];
        int index = 0;
        double norm = 0;
        foreach (var val in valuesArray.EnumerateArray())
        {
            if (val.ValueKind != JsonValueKind.Number || !val.TryGetSingle(out var number) || !float.IsFinite(number))
                throw new FormatException("Gemini embedding contains an invalid numeric component.");
            floatArray[index++] = number; norm += (double)number * number;
        }
        if (norm == 0) throw new FormatException("Gemini embedding has zero magnitude.");

        return floatArray;
    }
}
