using System.Net;
using System.Text.Json;

namespace MeuralManager.Core.Api;

// Repeats a read that failed for a passing reason (slow answer, dropped connection, Meural error).
// Only for reads: they change nothing, so repeating one is safe. Changes go through TimeoutGuard.
public static class ReadRetry
{
    // The pause before each repeat, so three attempts in all.
    public static readonly IReadOnlyList<TimeSpan> DefaultDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5)];

    public static async Task<T> RunAsync<T>(
        Func<CancellationToken, Task<T>> read, string what, IProgress<string>? progress, CancellationToken ct,
        IReadOnlyList<TimeSpan>? delays = null)
    {
        delays ??= DefaultDelays;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await read(ct);
            }
            catch (Exception ex) when (attempt < delays.Count && !ct.IsCancellationRequested && IsTransient(ex))
            {
                progress?.Report($"{Describe(ex)} Trying again ({attempt + 2} of {delays.Count + 1}). [{what}]");
                await Task.Delay(delays[attempt], ct);
            }
        }
    }

    public static bool IsTransient(Exception ex) => ex switch
    {
        // HttpClient reports its own time limit as a cancellation.
        OperationCanceledException or TimeoutException or IOException or MeuralCannotConnectException => true,
        // A cut-off answer or an HTML error page sent as a success.
        JsonException => true,
        HttpRequestException { StatusCode: { } status } => IsTransient(status),
        HttpRequestException => true,
        _ => false,
    };

    private static bool IsTransient(HttpStatusCode status) => (int)status is 408 or 429 or >= 500;

    // The reason in words for the person using the app.
    public static string Describe(Exception ex) => ex switch
    {
        OperationCanceledException or TimeoutException => "Meural took too long to answer.",
        HttpRequestException { StatusCode: { } status } => $"Meural answered with error {(int)status}.",
        HttpRequestException or IOException => $"The connection to Meural failed: {ex.Message}",
        JsonException => "Meural sent an answer the app couldn't read.",
        _ => ex.Message,
    };
}
