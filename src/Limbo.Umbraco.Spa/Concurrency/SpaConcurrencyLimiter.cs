using System;
using System.Threading;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using Limbo.Umbraco.Spa.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Limbo.Umbraco.Spa.Concurrency;

/// <summary>
/// Limits how many SPA API requests may execute at the same time. Shared by all requests in the process.
/// </summary>
public class SpaConcurrencyLimiter : IDisposable {

    private readonly ConcurrencyLimiter _limiter;
    private readonly PathString[] _paths;

    #region Properties

    /// <summary>
    /// Gets the concurrency configuration used by this limiter.
    /// </summary>
    public SpaConcurrencyConfiguration Configuration { get; }

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance based on the specified <paramref name="options"/>.
    /// </summary>
    /// <param name="options">The SPA configuration.</param>
    public SpaConcurrencyLimiter(IOptions<SpaConfiguration> options) : this(options.Value.Concurrency) { }

    /// <summary>
    /// Initializes a new instance based on the specified <paramref name="configuration"/>.
    /// </summary>
    /// <param name="configuration">The concurrency configuration.</param>
    public SpaConcurrencyLimiter(SpaConcurrencyConfiguration configuration) {

        Configuration = configuration;

        _limiter = new ConcurrencyLimiter(new ConcurrencyLimiterOptions {
            PermitLimit = Math.Max(1, configuration.PermitLimit),
            QueueLimit = Math.Max(0, configuration.QueueLimit),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        });

        _paths = new PathString[configuration.Paths.Count];
        int i = 0;
        foreach (string path in configuration.Paths) {
            _paths[i++] = new PathString("/" + path.Trim().Trim('/'));
        }

    }

    #endregion

    #region Member methods

    /// <summary>
    /// Returns whether the specified <paramref name="request"/> should be limited.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns><c>true</c> if the request is a SPA API request and the limit is enabled; otherwise, <c>false</c>.</returns>
    public virtual bool IsLimited(HttpRequest request) {
        if (!Configuration.Enabled) return false;
        foreach (PathString path in _paths) {
            if (request.Path.StartsWithSegments(path, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>
    /// Waits asynchronously for permission to execute a request.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the wait, typically when the client disconnects.</param>
    /// <returns>A lease, which must be disposed when the request has executed. Check <see cref="RateLimitLease.IsAcquired"/> to see whether the request may execute.</returns>
    public ValueTask<RateLimitLease> AcquireAsync(CancellationToken cancellationToken) {
        return _limiter.AcquireAsync(1, cancellationToken);
    }

    /// <summary>
    /// Gets statistics for the limiter, e.g. the number of available permits and queued requests.
    /// </summary>
    public RateLimiterStatistics? GetStatistics() {
        return _limiter.GetStatistics();
    }

    /// <inheritdoc />
    public void Dispose() {
        _limiter.Dispose();
        GC.SuppressFinalize(this);
    }

    #endregion

}
