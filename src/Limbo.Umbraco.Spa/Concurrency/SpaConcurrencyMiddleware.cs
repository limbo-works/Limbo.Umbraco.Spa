using System;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Limbo.Umbraco.Spa.Concurrency;

/// <summary>
/// Middleware that limits how many SPA API requests may execute at the same time.
/// </summary>
/// <remarks>
/// Requests above the limit wait asynchronously in a queue without holding a thread, so the rest of the site
/// (backoffice, health checks, background jobs, media) still has threads to run on during a burst. When the queue is
/// full, the request is rejected right away instead of waiting for the reverse proxy to time out.
/// </remarks>
public class SpaConcurrencyMiddleware {

    private readonly RequestDelegate _next;
    private readonly SpaConcurrencyLimiter _limiter;

    /// <summary>
    /// Initializes a new instance of the middleware.
    /// </summary>
    /// <param name="next">The next middleware in the pipeline.</param>
    /// <param name="limiter">The limiter shared by all SPA API requests.</param>
    public SpaConcurrencyMiddleware(RequestDelegate next, SpaConcurrencyLimiter limiter) {
        _next = next;
        _limiter = limiter;
    }

    /// <summary>
    /// Processes the specified <paramref name="context"/>.
    /// </summary>
    /// <param name="context">The HTTP context of the current request.</param>
    public async Task InvokeAsync(HttpContext context) {

        if (!_limiter.IsLimited(context.Request)) {
            await _next(context);
            return;
        }

        RateLimitLease lease;

        try {
            lease = await _limiter.AcquireAsync(context.RequestAborted);
        } catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) {
            // The client disconnected while the request was waiting in the queue, so there is nobody to respond to
            return;
        }

        using (lease) {

            if (!lease.IsAcquired) {
                context.Response.StatusCode = _limiter.Configuration.RejectionStatusCode;
                context.Response.Headers.RetryAfter = "1";
                return;
            }

            await _next(context);

        }

    }

}
