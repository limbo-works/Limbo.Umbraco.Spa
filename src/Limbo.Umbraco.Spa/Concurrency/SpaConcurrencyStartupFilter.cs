using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Limbo.Umbraco.Spa.Concurrency;

/// <summary>
/// Adds <see cref="SpaConcurrencyMiddleware"/> at the start of the request pipeline, so SPA API requests are limited
/// before they reach any other middleware or controller. Solutions get the limit without changes to their
/// <c>Program.cs</c>.
/// </summary>
/// <remarks>
/// The limit is added as its own middleware instead of through <c>AddRateLimiter</c>, so it does not conflict with a
/// global rate limiter configured by the solution itself.
/// </remarks>
public class SpaConcurrencyStartupFilter : IStartupFilter {

    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) {
        return app => {
            app.UseMiddleware<SpaConcurrencyMiddleware>();
            next(app);
        };
    }

}
