using System;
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
    /// Gets or sets whether inbound redirect lookups should be skipped for requests that can't be a page, as determined
    /// by <see cref="RedirectLookupIgnoredExtensions"/> and <see cref="RedirectLookupIgnoredPathPrefixes"/>. Default is <c>true</c>.
    /// </summary>
    /// <remarks>
    /// Each inbound redirect lookup is a synchronous database query. Vulnerability scanners request thousands of unique
    /// URLs (e.g. <c>/wp-login.php</c> or <c>/cgi-bin/test.cgi</c>) that all end up as 404s, and since each URL is
    /// unique, the SPA micro cache never helps. Skipping the redirect lookups for such URLs keeps 404s cheap.
    ///
    /// Set to <c>false</c> if a site has legitimate redirects from URLs matching the ignored extensions or prefixes
    /// (e.g. from an old PHP site).
    /// </remarks>
    public bool SkipRedirectLookupForIgnoredPaths { get; set; } = true;

    /// <summary>
    /// Gets or sets the file extensions (including the leading dot) for which inbound redirect lookups are skipped
    /// when <see cref="SkipRedirectLookupForIgnoredPaths"/> is <c>true</c>.
    /// </summary>
    /// <remarks>Values added through configuration are added to the default values.</remarks>
    public HashSet<string> RedirectLookupIgnoredExtensions { get; set; } = new(StringComparer.OrdinalIgnoreCase) {
        ".php",
        ".jsp",
        ".cgi",
        ".ccp",
        ".env",
        ".ini",
        ".sql",
        ".bak",
        ".git",
        ".js",
        ".css",
        ".map"
    };

    /// <summary>
    /// Gets or sets the path prefixes for which inbound redirect lookups are skipped when
    /// <see cref="SkipRedirectLookupForIgnoredPaths"/> is <c>true</c>. Matching is case-insensitive.
    /// </summary>
    /// <remarks>Values added through configuration are added to the default values.</remarks>
    public List<string> RedirectLookupIgnoredPathPrefixes { get; set; } = [
        "/_nuxt/",
        "/wp-",
        "/cgi-bin/",
        "/.git",
        "/.env",
        "/.well-known/"
    ];

}