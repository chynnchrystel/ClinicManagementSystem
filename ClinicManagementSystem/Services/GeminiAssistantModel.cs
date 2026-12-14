using Google.GenAI;
using Google.GenAI.Types;

namespace ClinicManagementSystem.Services;

/// <summary>The AI model behind the appointment assistant. Kept behind an interface so tests can replace it.</summary>
public interface IAssistantModel
{
    /// <summary>False when no API key is configured; the assistant then answers from its built-in FAQ only.</summary>
    bool IsConfigured { get; }

    /// <summary>Returns the model's answer, or null when it gave no complete answer.</summary>
    Task<string?> AskAsync(string instructions, string question, CancellationToken ct = default);
}

/// <summary>
/// Google Gemini through the official Google.GenAI SDK, called from the server only.
/// The key is read from user secrets or an environment variable and is never sent to the browser:
///   dotnet user-secrets set "Assistant:GeminiApiKey" "..."
/// </summary>
public sealed class GeminiAssistantModel : IAssistantModel, IDisposable
{
    private const int TimeoutMilliseconds = 20_000;

    private readonly string _model;
    private readonly Client? _client;

    public GeminiAssistantModel(IConfiguration config)
    {
        _model = config["Assistant:Model"] is { Length: > 0 } model ? model : "gemini-3.5-flash-lite";
        var apiKey = config["Assistant:GeminiApiKey"]?.Trim();
        if (string.IsNullOrEmpty(apiKey)) return;

        _client = new Client(enterprise: false, apiKey: apiKey, httpOptions: new HttpOptions
        {
            Timeout = TimeoutMilliseconds,
            // No retries: the free tier counts every request, and the FAQ can answer straight away.
            RetryOptions = new HttpRetryOptions { Attempts = 1 }
        });
    }

    public bool IsConfigured => _client is not null;

    public async Task<string?> AskAsync(string instructions, string question, CancellationToken ct = default)
    {
        if (_client is null) return null;

        var response = await _client.Models.GenerateContentAsync(_model, question, new GenerateContentConfig
        {
            SystemInstruction = new Content { Parts = new List<Part> { new() { Text = instructions } } },
            // Short booking answers need little reasoning; the token limit includes the model's thinking.
            ThinkingConfig = new ThinkingConfig { ThinkingLevel = ThinkingLevel.Low },
            MaxOutputTokens = 2048,
            Store = false // ask Google not to keep the request in the project's logs
        }, ct);

        // Anything but a normal stop (token limit, safety block) would be an incomplete answer.
        var finished = response.Candidates?.FirstOrDefault()?.FinishReason == FinishReason.Stop;
        return finished ? response.Text?.Trim() : null;
    }

    public void Dispose() => _client?.Dispose();
}
