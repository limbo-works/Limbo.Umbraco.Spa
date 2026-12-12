using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using Limbo.Umbraco.Spa.Constants;
using Limbo.Umbraco.Spa.Exceptions;
using Limbo.Umbraco.Spa.Models;
using Skybrud.Essentials.Common;
using Skybrud.Essentials.Strings.Extensions;
using Skybrud.Umbraco.Redirects.Extensions;
using Skybrud.Umbraco.Redirects.Models;
using Skybrud.Umbraco.Redirects.Models.Outbound;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace Limbo.Umbraco.Spa;

public partial class SpaRequestHelper {

    /// <summary>
    /// SPA request event method responsible for initializing the arguments of the request.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void InitArguments(SpaRequest request) {
        request.Arguments = new SpaRequestOptions(request, this);
    }

    /// <summary>
    /// SPA request event method responsible for determining the domain and culture of <paramref name="request"/>.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void FindDomainAndCulture(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);

        // Find the domain (sets the "Domain" and "CultureInfo" of "request")
        DomainRepository.FindDomain(request, request.Arguments.Uri);

        // Get a reference to the current Umbraco context
        IUmbracoContext umbracoContext = UmbracoContextAccessor.GetRequiredUmbracoContext();

        if (request.Arguments.PageId > 0) {

            // If a page ID was specifically specified for the request, it may mean that we're
            // in preview mode or that the "url" parameter isn't specified. In either case, we
            // need to find the assigned domain of the requested node (or it's ancestor) so we
            // can determine the site node

            // TODO: Look at the "siteId" parameter as well (might be relevant for virtual content etc.)

            IPublishedContent? c = umbracoContext.Content.GetById(request.Arguments.PageId);

            if (c != null) {

                request.Domain = DomainRepository.DomainForNode(c, request.Arguments.Uri, request.Arguments.QueryString["culture"]);

                if (!string.IsNullOrWhiteSpace(request.Domain?.Culture)) {
                    request.CultureInfo = CultureInfo.GetCultureInfo(request.Domain.Culture);
                }

            }

        } else if (request.Arguments.PageKey != Guid.Empty) {

            // If a page ID was specifically specified for the request, it may mean that we're
            // in preview mode or that the "url" parameter isn't specified. In either case, we
            // need to find the assigned domain of the requested node (or it's ancestor) so we
            // can determine the site node

            // TODO: Look at the "siteId" parameter as well (might be relevant for virtual content etc.)

            IPublishedContent? c = umbracoContext.Content.GetById(request.Arguments.PageKey);

            if (c != null) {

                request.Domain = DomainRepository.DomainForNode(c, request.Arguments.Uri, request.Arguments.QueryString["culture"]);

                if (!string.IsNullOrWhiteSpace(request.Domain?.Culture)) {
                    request.CultureInfo = CultureInfo.GetCultureInfo(request.Domain.Culture);
                }

            }

        }

        // Set the domain content node if available
        if (request.Domain?.ContentId is {} domainContentId) request.DomainContent = umbracoContext.Content.GetById(domainContentId);

        // Make sure to overwrite the variation context
        VariationContextAccessor.VariationContext = new VariationContext(request.CultureInfo.Name);

    }

    /// <summary>
    /// SPA request event method responsible for updating the arguments of the request. Most arguments are
    /// determined directly from the request (e.g. from the query string), while some information is determined
    /// while the request is processed.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void UpdateArguments(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);

        // If "pageId" exists, prefer content from that node
        if (request.Arguments.PageId > 0) {
            IPublishedContent? c = UmbracoContextAccessor.GetRequiredUmbracoContext().Content.GetById(request.Arguments.PageId);
            if (c != null) {
                request.Arguments.Url = c.Url();
                request.Arguments.PageKey = c.Key;
            }
        } else if (request.Arguments.PageKey != Guid.Empty) {
            IPublishedContent? c = UmbracoContextAccessor.GetRequiredUmbracoContext().Content.GetById(request.Arguments.PageKey);
            if (c != null) {
                request.Arguments.Url = c.Url();
                request.Arguments.PageId = c.Id;
            }
        }

        // Check exit conditions
        if (request.Arguments.SiteId > 0) return;
        if (string.IsNullOrWhiteSpace(request.Arguments.HostName)) return;

        // Try get siteId from the domain
        if (request.Arguments.IsDefaultPort && TryGetDomain(request.Arguments.HostName, out IDomain? domain)) {
            // TODO: Should we set "request.Domain" here?
            request.Arguments.SiteId = domain.RootContentId ?? -1;
        }

        if (TryGetDomain(request.Arguments.HostName + ":" + request.Arguments.PortNumber, out domain)) {
            // TODO: Should we set "request.Domain" here?
            request.Arguments.SiteId = domain.RootContentId ?? -1;
        }

    }

    /// <summary>
    /// If preview mode is enabled, checks whether the user is authenticated in the Umbraco backoffice. If not,
    /// <see cref="SpaRequest.Response"/> will be set to a <see cref="HttpStatusCode.Unauthorized"/> error response.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void ValidatePreviewAccess(SpaRequest request) {

        if (!request.IsPreview) return;

        if (!HasBackofficeIdentity(request.HttpContext)) {
            request.Response = ReturnError(HttpStatusCode.Unauthorized, "User not authenticated.");
        }

    }

    /// <summary>
    /// Virtual method responsible for finding the <see cref="IPublishedContent"/> representing the site node.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void InitSite(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);

        // If a previous step has already determined the site node, we should return right away
        if (request.Site is not null) return;

        // Get a reference to the site node
        request.Site = UmbracoContextAccessor
            .GetRequiredUmbracoContext()
            .Content
            .GetById(request.Arguments.SiteId);

        // Throw an exception if we can't determine the site node
        if (request.Site == null) throw new SpaSiteNotFoundException(request, "Unable to determine site node from request.");

    }

    private void PostInitSite(SpaRequest request) {
        request.SiteId = request.Site?.Id ?? request.SiteId;
    }

    /// <summary>
    /// Virtual method called before the controller will attempt to look up the <see cref="IPublishedContent"/> representing the requested page.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void PreContentLookup(SpaRequest request) { }

    /// <summary>
    /// Virtual method for looking up the <see cref="IPublishedContent"/> representing the requested page.
    ///
    /// This method will automatically handle the <c>umbracoInternalRedirectId</c> property when present.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void ContentLookup(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);

        // Return here as the content item already has been populated
        if (request.Content != null) return;

        // We should probably handle preview mode
        if (request.IsPreview) {

            // Get a reference to the current Umbraco context
            IUmbracoContext context = UmbracoContextAccessor.GetRequiredUmbracoContext();

            // TODO: could we use "IPublishedContentCache" directly instead?

            // Get a reference to the current page (fetched regardless of "parts" as the URL determines the culture)
            request.Content = context.Content.GetById(true, request.Arguments.PageId) ?? context.Content.GetById(true, request.Arguments.PageKey);

        } else {

            // Get a reference to the current page (fetched regardless of "parts" as the URL determines the culture)
            request.Content = GetContentFromRequest(request);

        }

        // Handle "umbracoInternalRedirectId" when present
        if (request.Content != null && request.Content.HasValue(SkyConstants.Properties.UmbracoInternalRedirect)) {
            request.Content = request.Content.Value<IPublishedContent>(SkyConstants.Properties.UmbracoInternalRedirect);
        }

    }

    /// <summary>
    /// Virtual method called after the controller will attempt to look up the <see cref="IPublishedContent"/>
    /// representing the requested page.
    /// </summary>
    /// <example>
    /// This method can be used for creating custom internal redirects (showing another page than the one that was
    /// actually requested). In our typical site setup, we have a culture node with settings for that particular
    /// culture - e.g. site name and similar. The culture node mostly a settings node, and as such it doesn't have
    /// any content. So when a user requests the culture node (e.g. with a URL such as <c>/da/</c> or <c>/en/</c>),
    /// we set the current page as the frontpage of the culture instead:
    /// <code>
    /// protected override void PostContentLookup(SpaRequest request) {
    ///
    ///     // Skip if we don't have a content item
    ///     if (request.Content == null) return;
    ///
    ///     // If "content" matches the culture node, we get the content of the front page instead
    ///     if (request.Content.ContentType.Alias == SkyConstants.DocumentTypes.Culture) {
    ///         request.Content = request.Content.FirstChild(SkyConstants.DocumentTypes.FrontPage) ?? request.Content;
    ///     }
    ///
    /// }
    /// </code>
    /// </example>
    /// <param name="request">The current SPA request.</param>
    protected virtual void PostContentLookup(SpaRequest request) { }

    /// <summary>
    /// Virtual method called before the controller will attempt to look up the <see cref="IPublishedContent"/> representing the culture node of the current request.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void PreSetupCulture(SpaRequest request) { }

    /// <summary>
    /// Virtual method for looking up the <see cref="IPublishedContent"/> representing the culture node of the current request.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void SetupCulture(SpaRequest request) {
        if (request.Site != null) return;
        request.Culture = request.Site;
    }

    /// <summary>
    /// Virtual method called after the controller will attempt to look up the <see cref="IPublishedContent"/> representing the culture node of the current request.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void PostSetupCulture(SpaRequest request) { }

    /// <summary>
    /// Populates the <see cref="SpaRequest.SiteModel"/> property based on <see cref="SpaRequest.Site"/> (and <see cref="SpaRequest.Culture"/> if present).
    ///
    /// The site model is an instance of <see cref="SpaSiteModel"/> (or it may be a subclass thereof if <see cref="InitSiteModel"/> is overridden).
    /// </summary>
    /// <example>
    /// You use your own site model by overriding the method similar to as shown below. Notice that your site model must extend the <see cref="SpaSiteModel"/> class.
    /// <code>
    /// protected override void InitSiteModel(SpaRequest request) {
    /// 	if (request.Site == null) return;
    /// 	request.SiteModel = new VeggySiteModel(request.Site, request.Culture);
    /// }
    /// </code>
    /// </example>
    /// <param name="request">The current request.</param>
    protected virtual void InitSiteModel(SpaRequest request) {
        if (request.Site == null) return;
        PropertyNotSetException.ThrowIfNull(request.Culture);
        request.SiteModel = new SpaSiteModel(request.Site, request.Culture);
    }

    /// <summary>
    /// Virtual method used for handling 404 error pages. This method will automatically set
    /// <see cref="SpaSiteModel.NotFoundPage"/> as the current page if present, and
    /// <see cref="SpaRequest.Content"/> hasn't already been populated.
    ///
    /// Notice that the <see cref="SpaSiteModel.NotFoundPage"/> property will not automatically be populated as it
    /// doesn't know how your site defines the 404 error page. You can set the property by creating your own site
    /// model that extends the <see cref="SpaSiteModel"/> class.
    /// </summary>
    /// <example>
    /// Example on how to populate the <see cref="SpaSiteModel.NotFoundPage"/> property:
    /// <code>
    /// public class MySiteModel : SpaSiteModel {
    ///
    ///     public MySiteModel(IPublishedContent site) : this(site, null) { }
    ///
    ///     public MySiteModel(IPublishedContent site, IPublishedContent culture) : base(site, culture) {
    ///         NotFoundPage = Culture.TypedContent("skyNotFoundPage");
    ///     }
    ///
    /// }
    /// </code>
    /// </example>
    /// <param name="request">The current request.</param>
    protected virtual void HandleNotFound(SpaRequest request) {

        // Return now if we already have a content item
        if (request.Content != null) return;

        HandleInboundRedirects(request);

        // Make sure to set the status as 404
        request.ResponseStatusCode = HttpStatusCode.NotFound;

        // Set "content" to the not found page
        request.Content = request.SiteModel?.NotFoundPage;

    }

    /// <summary>
    /// Virtual method for handling inbound redirects.
    /// </summary>
    /// <param name="request">The current request.</param>
    /// <returns><c>true</c> if a redirect was found, otherwise <c>false</c>.</returns>
    protected virtual bool HandleInboundRedirects(SpaRequest request) {
        if (!ShouldLookupInboundRedirects(request)) return false;
        if (HandleSkybrudRedirect(request)) return true;
        if (HandleUmbracoRedirect(request)) return true;
        return false;
    }

    /// <summary>
    /// Virtual method for determining whether inbound redirects should be looked up for <paramref name="request"/>.
    ///
    /// Each lookup is a synchronous database query, so this method returns <c>false</c> for URLs that can't be a
    /// page (e.g. <c>/wp-login.php</c> or <c>/_nuxt/abc123.js</c>), as configured through
    /// <see cref="Configuration.SpaConfiguration.SkipRedirectLookupForIgnoredPaths"/>,
    /// <see cref="Configuration.SpaConfiguration.RedirectLookupIgnoredExtensions"/> and
    /// <see cref="Configuration.SpaConfiguration.RedirectLookupIgnoredPathPrefixes"/>.
    /// </summary>
    /// <param name="request">The current request.</param>
    /// <returns><c>true</c> if inbound redirects should be looked up; otherwise, <c>false</c>.</returns>
    protected virtual bool ShouldLookupInboundRedirects(SpaRequest request) {

        if (!Settings.SkipRedirectLookupForIgnoredPaths) return true;

        string path = request.Uri.AbsolutePath;

        foreach (string prefix in Settings.RedirectLookupIgnoredPathPrefixes) {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        }

        string extension = Path.GetExtension(path.TrimEnd('/'));
        return extension.Length == 0 || !Settings.RedirectLookupIgnoredExtensions.Contains(extension);

    }

    /// <summary>
    /// Virtual method for handling inbound redirects created by editors through Skybrud's redirects package.
    ///
    /// The redirects handled by this method are the ones retrieved through the <c>IRedirectsService</c> service.
    /// </summary>
    /// <param name="request">The current request.</param>
    /// <returns><c>true</c> if a redirect was found, otherwise <c>false</c>.</returns>
    protected virtual bool HandleSkybrudRedirect(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);
        PropertyNotSetException.ThrowIfNull(request.Site);

        // Get the path and query string of the request
        string requestUrl = request.Uri.PathAndQuery.UrlDecode();

        // Determine the key of the domain or site node
        Guid rootNodeKey = request.DomainContent?.Key ?? request.Site.Key;

        // Look for a matching redirect. When a root node is specified, Skybrud's redirects service matches both site
        // specific redirects and global redirects in a single query (site specific redirects take precedence), so a
        // separate lookup for global redirects would just be a second, identical database query
        IRedirect? redirect = RedirectsService.GetRedirectByUrl(rootNodeKey, requestUrl);

        // Exit if not redirect is found
        if (redirect == null) return false;

        // Calculate the current URL of the destination. If query string forwarding is enabled, this then also
        // involves merging the two query strings
        string destinationUrl = RedirectsService.GetDestinationUrl(redirect, request.Arguments.Uri);

        // Return a redirect response based on the Skybrud redirect
        request.Response = ReturnRedirect(request, destinationUrl, redirect.IsPermanent);

        // Return true as we found a matching redirect
        return true;

    }

    /// <summary>
    /// Virtual method for handling redirects created automatically by Umbraco when editors rename and move content. The redirects handled by this method are the ones retrieved through the <see cref="IRedirectUrlService"/> service.
    /// </summary>
    /// <param name="request">The current request.</param>
    /// <returns><c>true</c> if a redirect was found, otherwise <c>false</c>.</returns>
    protected virtual bool HandleUmbracoRedirect(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);
        PropertyNotSetException.ThrowIfNull(request.Site);

        // Determine the ID of the domain or site node
        int rootNodeId = request.DomainContent?.Id ?? request.Site.Id;

        // Get the URL without the domain and query string
        string requestUrl = request.Uri.AbsolutePath.UrlDecode().TrimEnd('/');

        // Look for a matching redirect
        IRedirectUrl? umbRedirect = RedirectUrlService.GetMostRecentRedirectUrl(rootNodeId + requestUrl);
        if (umbRedirect == null) return false;

        // Get the destination page from the content cache
        IPublishedContent? newContent = UmbracoContextAccessor.GetRequiredUmbracoContext().Content.GetById(umbRedirect.ContentId);
        if (newContent == null) return false;

        // Send a redirect response if a page was found
        request.Response = ReturnRedirect(request, newContent.Url(), true);
        return true;

    }

    /// <summary>
    /// Virtual method for handling outbound redirects - which is redirects pointing from content in Umbraco to somewhere else.
    /// </summary>
    /// <param name="request">The current request.</param>
    protected virtual void HandleOutboundRedirects(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);

        // Get the outbound URL from the current page (if set)
        IOutboundRedirect? redirect = request.Content?.GetOutboundRedirect();
        if (redirect is not { HasDestination: true }) return;

        // If the redirect is valid, we'll set the response to return a redirect
        string destinationUrl = RedirectsService.GetDestinationUrl(redirect, request.Arguments.Uri);
        request.Response = ReturnRedirect(request, destinationUrl, redirect.IsPermanent);

    }

    /// <summary>
    /// Virtual method executed right before <see cref="InitContentModel"/>.
    /// </summary>
    /// <param name="request"></param>
    protected virtual void PreInitModels(SpaRequest request) { }

    /// <summary>
    /// Virtual method for initializing the <see cref="SpaContentModel"/> representing the requested page.
    ///
    /// The default implementation is able to detect models from ModelsBuilder, in which case it may not be
    /// necessary to override this method. On the other hand, you can create your own implementation to get a
    /// better control of the model returned for a given (type of) page.
    /// </summary>
    /// <example>
    /// For more control over the returned models, you can override the method as shown below.
    /// <code>
    /// protected override void InitContentModel(SpaRequest request) {
    ///
    ///     if (request.Content == null || request.Arguments.Parts.Contains(SpaApiPart.Content) == false) return;
    ///
    ///     switch (request.Content.ContentType.Alias) {
    ///
    ///         case "myArticle":
    ///             request.ContentModel = new MyArticle(request.Content);
    ///             break;
    ///
    ///     }
    ///
    /// }
    /// </code>
    /// </example>
    /// <param name="request">The current SPA request.</param>
    protected virtual void InitContentModel(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);
        PropertyNotSetException.ThrowIfNull(request.Content);

        // Skip this part if the "content" part wasn't requested
        if (!request.Arguments.Parts.Contains(SpaApiPart.Content)) return;

        // Initialize the new model
        request.ContentModel = ContentFactory.CreateContentModel(request.Content, new PublishedValueFallback(UmbracoServiceContext, VariationContextAccessor), request);

    }

    /// <summary>
    /// Virtual method responsible for initializing the navigation part of the response. The navigation model is
    /// only initialized if <see cref="SpaApiPart.Navigation"/> is present in the request arguments.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void InitNavigationModel(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);
        PropertyNotSetException.ThrowIfNull(request.DataModel);
        PropertyNotSetException.ThrowIfNull(request.SiteModel);

        // Skip this part if the "navigation" part wasn't requested
        if (!request.Arguments.Parts.Contains(SpaApiPart.Navigation)) return;

        // Initialize the navigation model
        request.DataModel.Navigation = request.SiteModel.GetNavigation();

    }

    /// <summary>
    /// Virtual method responsible for initializing custom models/part of the response.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void InitCustomModels(SpaRequest request) { }

    /// <summary>
    /// Virtual method executed right after <see cref="InitContentModel"/>.
    /// </summary>
    /// <param name="request"></param>
    protected virtual void PostInitModels(SpaRequest request) { }

    /// <summary>
    /// Virtual method responsible for initialing the main data model of the SPA response.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void InitDataModel(SpaRequest request) {
        request.DataModel = new SpaDataModel(request);
    }

    /// <summary>
    /// Virtual method responsible for reading from the micro cache. Micro caching is only enabled if
    /// <see cref="SpaRequestOptions.EnableCaching"/> is <c>true</c>.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void ReadFromCache(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);

        // Skip if caching is disabled
        if (!request.Arguments.EnableCaching) return;

        // Get the cache key of "request"
        string cacheKey = GetCacheKey(request);

        // Attempt to get the cached model from the runtime cache
        if (AppCaches.RuntimeCache.Get(cacheKey) is not SpaCachedModel cached) return;

        // Update the data model with the model from the cached
        request.DataModel = cached.Data;

        // Update the data model with properties specific to this request
        request.DataModel.ExecuteTimeMs = request.Stopwatch.ElapsedMilliseconds;
        request.DataModel.IsCached = true;

        // Update the status code based on the cached model (e.g. 404)
        request.ResponseStatusCode = request.DataModel.Meta.StatusCode;

        // Update the culture info of the current request
        request.CultureInfo = cached.CultureInfo;

        // Set the culture of the current thread/request
        Thread.CurrentThread.CurrentCulture = Thread.CurrentThread.CurrentUICulture = request.CultureInfo;

    }

    /// <summary>
    /// Virtual method executed right before the data model is pushed to the runtime cache.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    private void PrePushToCache(SpaRequest request) {
        if (request.DataModel is not { ExecuteTimeMs: < 0 }) return;
        request.DataModel.ExecuteTimeMs = request.Stopwatch.ElapsedMilliseconds;
    }

    /// <summary>
    /// Virtual method responsible for pushing the data model to the micro cache.  Micro caching is only enabled if
    /// <see cref="SpaRequestOptions.EnableCaching"/> is <c>true</c>.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void PushToCache(SpaRequest request) {

        PropertyNotSetException.ThrowIfNull(request.Arguments);

        if (request.DataModel == null) return;

        if (!request.Arguments.EnableCaching) return;

        // Get the cache key of "request"
        string cacheKey = GetCacheKey(request);

        // Insert the cached model into the runtime cache
        AppCaches.RuntimeCache.Insert(cacheKey, () => new SpaCachedModel(request.DataModel, request.CultureInfo), TimeSpan.FromSeconds(60));

    }

    /// <summary>
    /// Virtual method that is executed at the end of the page cycle. It doesn't really do anything by default, but
    /// you can override it to customize the response before it is sent to the client.
    ///
    /// Notice that this method is executed for both cached and non-cached responses.
    /// </summary>
    /// <param name="request">The current SPA request.</param>
    protected virtual void RaisinInTheSausageEnd(SpaRequest request) { }

}