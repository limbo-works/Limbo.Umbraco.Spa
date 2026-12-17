using System.Collections.Generic;
using System.Net;
using Limbo.Umbraco.Spa.Models;

namespace Limbo.Umbraco.Spa.Configuration;

/// <summary>
/// Class represrnting the global configuration of the SPA package.
/// </summary>
public class SpaConfiguration {

    /// <summary>
    /// Gets the query string mode. Possible values are:
    ///
    /// <ul>
    /// <li>
    ///     <strong>Auto</strong><br />
    ///     Looks for a <c>query</c> parameter (<see cref="SpaQueryStringMode.Encode"/>). If not found, uses
    ///     <see cref="SpaQueryStringMode.Legacy"/> as fallback.
    /// </li>
    /// <li>
    ///     <strong>Legacy</strong><br />
    ///     Uses the query string of the SPA API request, but filters out SPA specific parameters.
    /// </li>
    /// <li>
    ///     <strong>Encoded</strong><br />
    ///     Looks for a <c>query</c> parameter in the query string of the SPA API request holding the URL encoded client-side query string.
    /// </li>
    /// </ul>
    /// </summary>
    public SpaQueryStringMode QueryStringMode { get; set; } = SpaQueryStringMode.Auto;

    /// <summary>
    /// Gets whether the helper should overwrite the status code of responses returned by the helper. Default is <c>true</c>.
    ///
    /// When enabled, status codes like <see cref="HttpStatusCode.MovedPermanently"/>,
    /// <see cref="HttpStatusCode.TemporaryRedirect"/> and <see cref="HttpStatusCode.NotFound"/> will be set to
    /// <see cref="HttpStatusCode.OK"/>.
    /// </summary>
    public bool OverwriteStatusCodes { get; set; } = true;

    /// <summary>
    /// Gets or sets a list of known SPA parameters.
    /// </summary>
    /// <remarks>
    /// When processing an inbound SPA request, the query string may be a mix of SPA parameters and non-SPA parameters,
    /// so the parameters configured through this setting are then removed from the inbound query string exposed by the
    /// <see cref="SpaRequestOptions.Uri"/> and <see cref="SpaRequestOptions.QueryString"/> properties.
    /// </remarks>
    public HashSet<string> Parameters { get; set; } = [
        "appHost",
        "appProtocol",
        "navLevels",
        "navContext",
        "parts",
        "url",
        "siteId",
        "pageId",
        "culture",
        "cache"
    ];

    /// <summary>
    /// Gets or sets the configuration for limiting how many SPA API requests may execute at the same time.
    /// </summary>
    public SpaConcurrencyConfiguration Concurrency { get; set; } = new();

    /// <summary>
    /// Gets or sets the minimum number of thread pool threads to apply when the application starts.
    /// </summary>
    public SpaThreadPoolConfiguration ThreadPool { get; set; } = new();

}