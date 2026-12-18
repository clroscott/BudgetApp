using System.Net;
using System.Text;
using System.Text.Json;
using BudgetApp.Application.Ai;
using BudgetApp.Infrastructure.Ai;
using Microsoft.Extensions.Logging.Abstractions;

namespace BudgetApp.Tests.Infrastructure.Ai;

public sealed class OllamaColumnMappingClientTests
{
    private const string Mapping = """{"dateColumn":"Date","descriptionColumn":"Description","debitColumn":null,"creditColumn":null,"amountColumn":"Amount"}""";
    private static HttpResponseMessage Reply(string content = Mapping, bool done = true, string reason = "stop", string model = "qwen3.5:4b") =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new { model, done, done_reason = reason, message = new { role = "assistant", content } })) };
    private static OllamaColumnMappingClient Client(HttpMessageHandler handler, LocalAiOptions? options = null, LocalAiRequestGate? gate = null) =>
        new(new HttpClient(handler), options ?? new() { Enabled = true }, gate ?? new(), NullLogger<OllamaColumnMappingClient>.Instance);
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> run) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => run(request, ct); }
    private sealed class Availability(bool enabled) : IAiAvailability
    { public Task<AiAvailability> GetAvailabilityAsync(CancellationToken ct) => Task.FromResult(new AiAvailability(enabled, "test")); }
    [Fact]
    public async Task UsesPersistedSwitchInsteadOfInitialDefault_ButCannotOverrideForceDisabled()
    {
        var calls = 0;
        using var handler = new Handler((_, _) => { calls++; return Task.FromResult(Reply()); });
        using var gate = new LocalAiRequestGate();
        var options = new LocalAiOptions { Enabled = false };
        var client = new OllamaColumnMappingClient(new HttpClient(handler), options, gate, NullLogger<OllamaColumnMappingClient>.Instance, new Availability(true));
        await client.SuggestAsync(["Date", "Description", "Amount"], default); Assert.Equal(1, calls);
        options.ForceDisabled = true;
        Assert.Equal(AiFailure.Disabled, (await Assert.ThrowsAsync<AiRequestException>(() => client.SuggestAsync(["Date"], default))).Failure);
        Assert.False((await client.GetStatusAsync(default)).Enabled); Assert.Equal(1, calls);
    }
    [Fact]
    public async Task SendsOnlyHeadersToLoopback_WithBoundedStructuredRequest()
    {
        using var handler = new Handler(async (request, ct) => {
            Assert.Equal("http://127.0.0.1:11434/api/chat", request.RequestUri!.AbsoluteUri);
            var json = await request.Content!.ReadAsStringAsync(ct); using var body = JsonDocument.Parse(json);
            Assert.False(body.RootElement.GetProperty("stream").GetBoolean()); Assert.False(body.RootElement.GetProperty("think").GetBoolean());
            Assert.Equal(2048, body.RootElement.GetProperty("options").GetProperty("num_ctx").GetInt32());
            Assert.False(body.RootElement.GetProperty("format").GetProperty("additionalProperties").GetBoolean());
            Assert.DoesNotContain("accountId", json); Assert.DoesNotContain("tools", json);
            Assert.Contains("Description", body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString());
            return Reply();
        });
        Assert.Equal("Amount", (await Client(handler).SuggestAsync(["Date", "Description", "Amount"], default)).AmountColumn);
    }
    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("not json")]
    [InlineData("{\"dateColumn\":null,\"dateColumn\":null,\"descriptionColumn\":null,\"debitColumn\":null,\"creditColumn\":null,\"amountColumn\":null}")]
    [InlineData("{\"dateColumn\":null,\"descriptionColumn\":null,\"debitColumn\":null,\"creditColumn\":null,\"amountColumn\":null,\"secret\":\"provider-secret\"}")]
    [InlineData("{\"DateColumn\":null,\"descriptionColumn\":null,\"debitColumn\":null,\"creditColumn\":null,\"amountColumn\":null}")]
    [InlineData("{\"dateColumn\":123,\"descriptionColumn\":null,\"debitColumn\":null,\"creditColumn\":null,\"amountColumn\":null}")]
    public async Task RejectsInvalidMissingDuplicateExtraAndWrongTypedFields(string content)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Reply(content)));
        var error = await Assert.ThrowsAsync<AiRequestException>(() => Client(handler).SuggestAsync(["Date"], default));
        Assert.Equal(AiFailure.InvalidResponse, error.Failure); Assert.DoesNotContain("provider-secret", error.ToString());
    }
    [Theory]
    [InlineData(false, "stop", "qwen3.5:4b")]
    [InlineData(true, "length", "qwen3.5:4b")]
    [InlineData(true, "stop", "another:cloud")]
    public async Task RejectsUnfinishedTruncatedAndDifferentModel(bool done, string reason, string model)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Reply(done: done, reason: reason, model: model)));
        Assert.Equal(AiFailure.InvalidResponse, (await Assert.ThrowsAsync<AiRequestException>(() => Client(handler).SuggestAsync(["Date"], default))).Failure);
    }
    [Theory]
    [InlineData(302)] [InlineData(404)] [InlineData(500)]
    public async Task ProviderFailures_AreSanitizedAndNotRetried(int status)
    {
        var requests = 0;
        using var handler = new Handler((_, _) => { requests++; return Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent("private provider error") }); });
        var error = await Assert.ThrowsAsync<AiRequestException>(() => Client(handler).SuggestAsync(["Date"], default));
        Assert.Equal(AiFailure.Unavailable, error.Failure); Assert.DoesNotContain("private provider", error.ToString()); Assert.Equal(1, requests);
    }
    [Fact]
    public async Task CapsResponseSize()
    {
        using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string('x', 65537)) }));
        Assert.Equal(AiFailure.InvalidResponse, (await Assert.ThrowsAsync<AiRequestException>(() => Client(handler).SuggestAsync(["Date"], default))).Failure);
    }
    [Fact]
    public async Task Disabled_DoesNotContactOllama_AndStatusDoesNotConnect()
    {
        using var handler = new Handler((_, _) => throw new Exception("Must not connect"));
        var client = Client(handler, new() { Enabled = false, Model = "bad config", Port = -1 });
        Assert.False((await client.GetStatusAsync(default)).Enabled);
        Assert.Equal(AiFailure.Disabled, (await Assert.ThrowsAsync<AiRequestException>(() => client.SuggestAsync(["Date"], default))).Failure);
    }
    [Fact]
    public async Task BusyRequests_AreRejected_AndCancellationReleasesCapacity()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new Handler(async (_, ct) => { started.TrySetResult(); await Task.Delay(Timeout.InfiniteTimeSpan, ct); return Reply(); });
        using var gate = new LocalAiRequestGate(); var client = Client(handler, gate: gate);
        using var cancellation = new CancellationTokenSource();
        var first = client.SuggestAsync(["Date"], cancellation.Token); await started.Task;
        Assert.Equal(AiFailure.Busy, (await Assert.ThrowsAsync<AiRequestException>(() => client.SuggestAsync(["Date"], default))).Failure);
        cancellation.Cancel(); await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        using var nextHandler = new Handler((_, _) => Task.FromResult(Reply()));
        Assert.NotNull(await Client(nextHandler, gate: gate).SuggestAsync(["Date"], default));
    }
    [Fact]
    public async Task Timeout_IsControlled()
    {
        using var handler = new Handler(async (_, ct) => { await Task.Delay(Timeout.InfiniteTimeSpan, ct); return Reply(); });
        var error = await Assert.ThrowsAsync<AiRequestException>(() => Client(handler, new() { Enabled = true, TimeoutSeconds = 1 }).SuggestAsync(["Date"], default));
        Assert.Equal(AiFailure.Timeout, error.Failure);
    }
    [Fact]
    public async Task Status_ReportsOnlyConfiguredModelAvailability()
    {
        using var handler = new Handler((request, _) => {
            Assert.Equal("/api/tags", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"models":[{"name":"qwen3.5:4b","private":"ignored"},{"name":"other:cloud"}]}""") });
        });
        var status = await Client(handler).GetStatusAsync(default); Assert.True(status.Installed); Assert.Equal("OllamaLocal", status.Provider);
    }
    [Theory]
    [InlineData("qwen3.5:cloud", 11434, 60)]
    [InlineData("https://example.com", 11434, 60)]
    [InlineData("qwen3.5", 11434, 60)]
    [InlineData("qwen3.5:4b", 0, 60)]
    [InlineData("qwen3.5:4b", 11434, 121)]
    public void EnabledConfiguration_RejectsCloudEndpointsAndUnboundedSettings(string model, int port, int timeout)
    { Assert.Throws<InvalidOperationException>(() => new LocalAiOptions { Model = model, Port = port, TimeoutSeconds = timeout }.Validate()); }
}
