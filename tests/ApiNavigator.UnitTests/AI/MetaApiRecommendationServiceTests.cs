using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ApiNavigator.Application.AI;
using ApiNavigator.Application.Discovery;
using ApiNavigator.Infrastructure.AI;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace ApiNavigator.UnitTests.AI;

public sealed class MetaApiRecommendationServiceTests
{
    [Fact]
    public async Task RecommendAsync_UsesEnvironmentKeyConfiguredModelAndGroundedCandidates()
    {
        var discovery = new StubDiscoverySource(CreateCandidates(2));
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;

        using var client = new HttpClient(new StubHttpMessageHandler(async (request, _) =>
        {
            capturedRequest = request;
            capturedBody = await request.Content!.ReadAsStringAsync();
            return JsonResponse("""{"choices":[{"message":{"content":"Use Weather API for forecasts."}}]}""");
        }));

        var service = CreateService(
            client,
            discovery,
            ("MODEL_API_KEY", "environment-secret"),
            ("MetaModelApi:Model", "test-model"));

        var result = await service.RecommendAsync(
            new ApiRecommendationRequest("A South African weather dashboard", "weather", "science"));

        Assert.Equal("Meta Model API", result.Provider);
        Assert.Equal("test-model", result.Model);
        Assert.Equal("Use Weather API for forecasts.", result.Analysis);
        Assert.Equal(2, result.Candidates.Count);
        Assert.Equal("Weather API 1", result.Candidates[0].Name);

        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Post, capturedRequest!.Method);
        Assert.Equal("https://api.meta.ai/v1/chat/completions", capturedRequest.RequestUri!.ToString());
        Assert.Equal("Bearer", capturedRequest.Headers.Authorization!.Scheme);
        Assert.Equal("environment-secret", capturedRequest.Headers.Authorization.Parameter);
        Assert.Equal("application/json", capturedRequest.Content!.Headers.ContentType!.MediaType);

        using var body = JsonDocument.Parse(capturedBody!);
        Assert.Equal("test-model", body.RootElement.GetProperty("model").GetString());
        var messages = body.RootElement.GetProperty("messages");
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        var userPrompt = messages[1].GetProperty("content").GetString();
        Assert.Contains("A South African weather dashboard", userPrompt);
        Assert.Contains("Weather API 1", userPrompt);
        Assert.Contains("Forecast information 1", userPrompt);

        Assert.Equal("weather", discovery.LastQuery!.SearchTerm);
        Assert.Equal("science", discovery.LastQuery.Category);
    }

    [Fact]
    public async Task RecommendAsync_UsesConfigurationKeyFallbackAndDefaultModel()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(JsonResponse("""{"choices":[{"message":{"content":"Recommendation."}}]}"""))));
        var service = CreateService(
            client,
            new StubDiscoverySource(CreateCandidates(1)),
            ("MetaModelApi:ApiKey", "configuration-secret"));

        var result = await service.RecommendAsync(
            new ApiRecommendationRequest("A project", "weather"));

        Assert.Equal("muse-spark-1.3", result.Model);
    }

    [Fact]
    public async Task RecommendAsync_ThrowsWhenApiKeyIsMissingBeforeCallingDependencies()
    {
        var discovery = new StubDiscoverySource(CreateCandidates(1));
        using var client = new HttpClient(new StubHttpMessageHandler(
            (_, _) => throw new InvalidOperationException("HTTP should not be called.")));
        var service = CreateService(client, discovery);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RecommendAsync(new ApiRecommendationRequest("A project", "weather")));

        Assert.Contains("MODEL_API_KEY", exception.Message);
        Assert.Equal(0, discovery.CallCount);
    }

    [Fact]
    public async Task RecommendAsync_ThrowsWhenProviderReturnsUnsuccessfulStatus()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))));
        var service = CreateService(
            client,
            new StubDiscoverySource(CreateCandidates(1)),
            ("MODEL_API_KEY", "test-secret"));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => service.RecommendAsync(new ApiRecommendationRequest("A project", "weather")));
    }

    [Fact]
    public async Task RecommendAsync_ThrowsWhenProviderReturnsEmptyAnalysis()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(JsonResponse("""{"choices":[{"message":{"content":" "}}]}"""))));
        var service = CreateService(
            client,
            new StubDiscoverySource(CreateCandidates(1)),
            ("MODEL_API_KEY", "test-secret"));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => service.RecommendAsync(new ApiRecommendationRequest("A project", "weather")));

        Assert.Contains("empty analysis", exception.Message);
    }

    [Fact]
    public async Task RecommendAsync_PropagatesMalformedProviderJson()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(JsonResponse("{ invalid json"))));
        var service = CreateService(
            client,
            new StubDiscoverySource(CreateCandidates(1)),
            ("MODEL_API_KEY", "test-secret"));

        await Assert.ThrowsAnyAsync<JsonException>(
            () => service.RecommendAsync(new ApiRecommendationRequest("A project", "weather")));
    }

    [Fact]
    public async Task RecommendAsync_PropagatesCallerCancellation()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(
            (_, _) => throw new InvalidOperationException("A cancelled request must not reach the handler.")));
        var service = CreateService(
            client,
            new StubDiscoverySource(CreateCandidates(1)),
            ("MODEL_API_KEY", "test-secret"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.RecommendAsync(
                new ApiRecommendationRequest("A project", "weather"),
                cancellation.Token));
    }

    [Fact]
    public async Task RecommendAsync_LimitsCandidatesSentToProviderAndReturnedToCaller()
    {
        string? capturedBody = null;
        using var client = new HttpClient(new StubHttpMessageHandler(async (request, _) =>
        {
            capturedBody = await request.Content!.ReadAsStringAsync();
            return JsonResponse("""{"choices":[{"message":{"content":"Recommendation."}}]}""");
        }));
        var service = CreateService(
            client,
            new StubDiscoverySource(CreateCandidates(10)),
            ("MODEL_API_KEY", "test-secret"));

        var result = await service.RecommendAsync(
            new ApiRecommendationRequest("A project", "weather"));

        Assert.Equal(8, result.Candidates.Count);
        using var body = JsonDocument.Parse(capturedBody!);
        var userPrompt = body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
        Assert.Contains("Weather API 7", userPrompt);
        Assert.DoesNotContain("Weather API 8", userPrompt);
    }

    private static MetaApiRecommendationService CreateService(
        HttpClient client,
        IApiDiscoverySource discovery,
        params (string Key, string? Value)[] settings)
    {
        var values = settings.ToDictionary(setting => setting.Key, setting => setting.Value);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        return new MetaApiRecommendationService(client, discovery, configuration);
    }

    private static IReadOnlyList<ApiDiscoveryResult> CreateCandidates(int count) =>
        Enumerable.Range(0, count)
            .Select(index => new ApiDiscoveryResult(
                $"Weather API {index}",
                $"Forecast information {index}",
                $"https://api.example.com/{index}",
                "https://docs.example.com",
                "https://docs.example.com/openapi.json",
                "Test directory",
                "https://directory.example.com",
                ["weather", "forecast"]))
            .ToArray();

    private static HttpResponseMessage JsonResponse(string content) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(content, Encoding.UTF8, "application/json")
        };

    private sealed class StubDiscoverySource(IReadOnlyList<ApiDiscoveryResult> results)
        : IApiDiscoverySource
    {
        public int CallCount { get; private set; }
        public ApiDiscoveryQuery? LastQuery { get; private set; }

        public Task<IReadOnlyList<ApiDiscoveryResult>> SearchAsync(
            ApiDiscoveryQuery query,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            LastQuery = query;
            return Task.FromResult(results);
        }
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
