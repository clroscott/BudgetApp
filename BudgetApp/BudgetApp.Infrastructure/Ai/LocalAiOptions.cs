using System.Text.RegularExpressions;

namespace BudgetApp.Infrastructure.Ai;

public sealed class LocalAiOptions
{
    public bool Enabled { get; set; }
    public bool ForceDisabled { get; set; }
    public string Model { get; set; } = "qwen3.5:4b";
    public int Port { get; set; } = 11434;
    public int TimeoutSeconds { get; set; } = 60;
    public void Validate()
    {
        if (Port is < 1 or > 65535 || TimeoutSeconds is < 1 or > 120 || Model is null || Model.Length > 80 ||
            !Regex.IsMatch(Model, @"\A[a-zA-Z0-9][a-zA-Z0-9_.-]*:[a-zA-Z0-9_.-]+\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)) ||
            Model.Contains("cloud", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Ai configuration requires a local model with an explicit tag, a valid loopback port and a 1–120 second timeout. Cloud models and custom endpoints are not supported.");
    }
}

// One active request per server process; no unbounded work queue on a laptop.
public sealed class LocalAiRequestGate : IDisposable
{
    internal SemaphoreSlim Semaphore { get; } = new(1, 1);
    public void Dispose() => Semaphore.Dispose();
}
