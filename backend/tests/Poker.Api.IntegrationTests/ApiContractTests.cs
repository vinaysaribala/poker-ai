using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Poker.Api.IntegrationTests;

public sealed class ApiContractTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiContractTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task LiveHealthIsHealthy()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task StatusUsesStableContractAndCorrelationHeader()
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/status");
        request.Headers.Add("X-Correlation-ID", "api-contract-test");

        var response = await client.SendAsync(request);
        var body = await response.Content.ReadFromJsonAsync<StatusResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal("ok", body.Status);
        Assert.Equal("Poker.Api", body.Service);
        Assert.Equal("1.0.0", body.Version);
        Assert.Equal("api-contract-test", response.Headers.GetValues("X-Correlation-ID").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task EchoRejectsBlankMessageAsProblemDetails()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/echo",
            new { Message = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("message", body);
        Assert.DoesNotContain("stack trace", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnknownRouteReturnsProblemDetailsWithoutStackTrace()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/not-a-route");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("stack trace", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GroupAccessRejectsUnvalidatedBearerToken()
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/groups/{Guid.NewGuid()}/access");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            "synthetic.invalid.token");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task OpenApiDocumentMatchesCheckedSnapshot()
    {
        using var client = _factory.CreateClient();

        var document = await client.GetStringAsync("/openapi/v1.json");
        var live = JsonNode.Parse(document);
        var snapshotPath = Path.GetFullPath(
            Path.Combine(
                AppContext.BaseDirectory,
                "../../../../../../contracts/openapi/poker-api-v1.json"));
        var snapshot = JsonNode.Parse(await File.ReadAllTextAsync(snapshotPath));

        Assert.NotNull(live);
        Assert.NotNull(snapshot);

        Assert.Equal(
            NormalizeJson(snapshot),
            NormalizeJson(live));
    }

    [Fact]
    public async Task MalformedJsonReturnsSafeProblemDetailsWithCorrelationHeader()
    {
        foreach (var environment in new[] { "Development", "Production" })
        {
            using var factory = _factory.WithWebHostBuilder(
                builder => builder.UseEnvironment(environment));
            using var client = factory.CreateClient();
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "/api/v1/echo")
            {
                Content = new StringContent(
                    "{",
                    System.Text.Encoding.UTF8,
                    "application/json"),
            };
            request.Headers.Add("X-Correlation-ID", $"malformed-json-{environment}");

            var response = await client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(
                "application/problem+json",
                response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(
                $"malformed-json-{environment}",
                response.Headers.GetValues("X-Correlation-ID").Single());
            Assert.True(
                body.Contains("\"title\":\"Invalid request\"", StringComparison.Ordinal)
                || body.Contains("\"title\":\"Bad Request\"", StringComparison.Ordinal),
                $"Unexpected malformed JSON problem title: {body}");
            Assert.Contains("\"status\":400", body);
            Assert.DoesNotContain("Exception", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("stack trace", body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task EchoContractIncludesTypedSuccessAndProblemResponses()
    {
        using var client = _factory.CreateClient();
        var document = await client.GetStringAsync("/openapi/v1.json");
        var root = JsonNode.Parse(document)?.AsObject();
        var echo = root?["paths"]?["/api/v1/echo"]?["post"]?.AsObject();

        Assert.NotNull(echo);
        var responses = echo["responses"]?.AsObject();
        Assert.NotNull(responses);
        Assert.Contains("200", responses);
        Assert.Contains("400", responses);
        Assert.NotNull(responses["200"]?["content"]?["application/json"]);
        Assert.NotNull(
            responses["400"]?["content"]?["application/problem+json"]);
    }

    [Fact]
    public async Task StatusContractIncludesTypedSuccessResponse()
    {
        using var client = _factory.CreateClient();
        var document = await client.GetStringAsync("/openapi/v1.json");
        var root = JsonNode.Parse(document)?.AsObject();
        var status = root?["paths"]?["/api/v1/status"]?["get"]?.AsObject();

        Assert.NotNull(status);
        var responses = status["responses"]?.AsObject();
        Assert.NotNull(responses);
        Assert.Contains("200", responses);
        Assert.NotNull(responses["200"]?["content"]?["application/json"]);
    }

    [Fact]
    public async Task OpenApiMarksOnlyGroupRoutesAsBearerProtected()
    {
        using var client = _factory.CreateClient();
        var document = await client.GetStringAsync("/openapi/v1.json");
        var root = JsonNode.Parse(document)?.AsObject();
        var scheme = root?["components"]?["securitySchemes"]?["Bearer"];
        var groupAccess = root?["paths"]?["/api/v1/groups/{groupId}/access"]?["get"];
        var publicStatus = root?["paths"]?["/api/v1/status"]?["get"];

        Assert.Equal("http", scheme?["type"]?.GetValue<string>());
        Assert.Equal("bearer", scheme?["scheme"]?.GetValue<string>());
        Assert.NotNull(groupAccess?["security"]);
        Assert.Null(publicStatus?["security"]);
    }

    private sealed record StatusResponse(
        string Status,
        string Service,
        string Version);

    private static string NormalizeJson(JsonNode? node)
    {
        if (node is null)
        {
            return "null";
        }

        var normalized = node.DeepClone();
        if (normalized is JsonObject root)
        {
            root.Remove("servers");
        }

        return normalized.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = false,
        });
    }
}
