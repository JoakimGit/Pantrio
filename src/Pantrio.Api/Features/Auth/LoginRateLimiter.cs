using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace Pantrio.Api.Features.Auth;

public sealed class LoginRateLimiter(TimeProvider timeProvider, IOptions<AuthOptions> options)
{
    private readonly ConcurrentDictionary<string, AttemptWindow> _windows = new();
    private readonly Lock _gate = new();
    private readonly AuthOptions _options = options.Value;

    public TimeSpan? GetRetryAfter(string clientKey)
    {
        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();
            if (!_windows.TryGetValue(clientKey, out var window))
            {
                return null;
            }

            var windowEnd = window.WindowStart.AddMinutes(_options.FailureWindowMinutes);
            if (now >= windowEnd)
            {
                _windows.TryRemove(clientKey, out _);
                return null;
            }

            return window.Failures >= _options.MaxLoginFailures ? windowEnd - now : null;
        }
    }

    public void RecordFailure(string clientKey)
    {
        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();

            if (_windows.TryGetValue(clientKey, out var window) &&
                now < window.WindowStart.AddMinutes(_options.FailureWindowMinutes))
            {
                _windows[clientKey] = window with { Failures = window.Failures + 1 };
            }
            else
            {
                _windows[clientKey] = new AttemptWindow(1, now);
            }
        }
    }

    public void Reset(string clientKey) => _windows.TryRemove(clientKey, out _);

    private sealed record AttemptWindow(int Failures, DateTimeOffset WindowStart);
}
