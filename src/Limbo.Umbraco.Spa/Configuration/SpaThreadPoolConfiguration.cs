namespace Limbo.Umbraco.Spa.Configuration;

/// <summary>
/// Class representing the minimum number of thread pool threads to apply when the application starts.
/// </summary>
/// <remarks>
/// When every thread in the thread pool is busy, the thread pool only injects new threads slowly (roughly one or two
/// per second). A higher minimum lets the application absorb a burst of requests right away. The values are only
/// applied if they are higher than the current minimum, so the minimum is never lowered. Use <c>0</c> to keep the
/// current value.
/// </remarks>
public class SpaThreadPoolConfiguration {

    /// <summary>
    /// Gets or sets the minimum number of worker threads. Default is <c>200</c>.
    /// </summary>
    public int MinWorkerThreads { get; set; } = 200;

    /// <summary>
    /// Gets or sets the minimum number of asynchronous I/O completion threads. Default is <c>200</c>.
    /// </summary>
    public int MinCompletionPortThreads { get; set; } = 200;

}
