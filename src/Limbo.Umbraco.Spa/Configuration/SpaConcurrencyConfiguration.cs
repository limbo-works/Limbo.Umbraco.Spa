using System.Collections.Generic;

namespace Limbo.Umbraco.Spa.Configuration;

/// <summary>
/// Class representing the configuration for limiting how many SPA API requests may execute at the same time.
/// </summary>
/// <remarks>
/// The SPA API runs synchronously, and Umbraco's synchronous database calls are sync-over-async, so each request
/// holds a thread pool thread while it waits for I/O. Without a limit, a burst of uncached requests can block every
/// thread in the thread pool and make the entire site hang. Requests above <see cref="PermitLimit"/> wait
/// asynchronously in a queue without holding a thread.
/// </remarks>
public class SpaConcurrencyConfiguration {

    /// <summary>
    /// Gets or sets whether the concurrency limit is enabled. Default is <c>true</c>.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum number of SPA API requests that may execute at the same time. Default is <c>64</c>.
    /// </summary>
    public int PermitLimit { get; set; } = 64;

    /// <summary>
    /// Gets or sets the maximum number of SPA API requests that may wait in the queue. A queued request does not hold
    /// a thread, and it leaves the queue if the client disconnects. When the queue is full, requests are rejected
    /// with <see cref="RejectionStatusCode"/>. Default is <c>2000</c>.
    /// </summary>
    public int QueueLimit { get; set; } = 2000;

    /// <summary>
    /// Gets or sets the status code returned when a request is rejected because the queue is full. Default is
    /// <c>503</c> (Service Unavailable).
    /// </summary>
    public int RejectionStatusCode { get; set; } = 503;

    /// <summary>
    /// Gets or sets the paths of the SPA API. A request is limited if its path starts with one of these paths
    /// (compared by path segments and ignoring case). Default is <c>/umbraco/api/spa</c> and <c>/api/spa</c>.
    /// </summary>
    /// <remarks>
    /// Values from configuration are added to the default values.
    /// </remarks>
    public HashSet<string> Paths { get; set; } = [
        "/umbraco/api/spa",
        "/api/spa"
    ];

}
