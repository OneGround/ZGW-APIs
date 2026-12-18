using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OneGround.ZGW.Common.Helpers;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Common.Web.Handlers;
using OneGround.ZGW.Common.Web.Services;
using OneGround.ZGW.Common.Web.Services.UriServices;
using OneGround.ZGW.DataAccess;
using OneGround.ZGW.Documenten.DataModel;
using OneGround.ZGW.Documenten.Web.Authorization;
using OneGround.ZGW.Documenten.Web.Configuration;
using OneGround.ZGW.Documenten.Web.Extensions;
using OneGround.ZGW.Documenten.Web.Notificaties;

namespace OneGround.ZGW.Documenten.Web.Handlers;

public abstract class DocumentenBaseHandler<T> : ZGWBaseHandler
{
    protected readonly ILogger<T> _logger;
    protected readonly INotificatieService _notificatieService;
    protected readonly IEntityUriService _uriService;
    protected readonly ApplicationConfiguration _applicationConfiguration;
    protected readonly AuthorizationContext _authorizationContext;
    protected readonly IDocumentKenmerkenResolver _documentKenmerkenResolver;

    public DocumentenBaseHandler(
        ILogger<T> logger,
        IConfiguration configuration,
        IEntityUriService uriService,
        IAuthorizationContextAccessor authorizationContextAccessor,
        IDocumentKenmerkenResolver documentKenmerkenResolver
    )
        : base(configuration, authorizationContextAccessor)
    {
        _logger = logger;
        _uriService = uriService;

        _applicationConfiguration = configuration.GetSection("Application").Get<ApplicationConfiguration>();
        if (_applicationConfiguration == null)
            throw new InvalidOperationException("Application section not found in appsettings.");

        _authorizationContext = authorizationContextAccessor.AuthorizationContext;
        _documentKenmerkenResolver = documentKenmerkenResolver;
    }

    public DocumentenBaseHandler(
        ILogger<T> logger,
        IConfiguration configuration,
        IEntityUriService uriService,
        IAuthorizationContextAccessor authorizationContextAccessor,
        INotificatieService notificatieService,
        IDocumentKenmerkenResolver documentKenmerkenResolver
    )
        : this(logger, configuration, uriService, authorizationContextAccessor, documentKenmerkenResolver)
    {
        _notificatieService = notificatieService;
    }

    /// <summary>
    /// Trims the trailing slash of the (new) informatieobjecttype of the version (it is stored without trailing slash, an older stored value may still have
    /// one) and determines whether the version changes the informatieobjecttype of the latest version of the document (the same definition as the business rules use).
    /// </summary>
    protected static bool IsInformatieObjectTypeChanged(
        EnkelvoudigInformatieObjectVersie versie,
        EnkelvoudigInformatieObjectVersie currentVersie,
        out string existingInformatieObjectType
    )
    {
        versie.InformatieObjectType = versie.InformatieObjectType?.TrimEnd('/');
        existingInformatieObjectType = currentVersie.GetCurrentInformatieObjectType();

        return !string.IsNullOrEmpty(versie.InformatieObjectType) && versie.InformatieObjectType != existingInformatieObjectType;
    }

    /// <summary>
    /// Pre-validation check for a changed informatieobjecttype: the caller must be authorized (scope Update) for the new type. It is checked before
    /// validation, so no information (existence, concept, catalogus) about types the caller has no rights on is leaked by validation errors.
    /// </summary>
    protected bool IsAuthorizedForNewInformatieObjectType(EnkelvoudigInformatieObjectVersie versie) =>
        _authorizationContext.IsAuthorized(versie.InformatieObjectType, null, AuthorizationScopes.Documenten.Update);

    /// <summary>
    /// Checks the new version with its informatieobjecttype and its (possibly derived) vertrouwelijkheidaanduiding against scope Update, also when the
    /// type did not change. When the type is unchanged, the type as stored on the document is used (the same string the existing-document check matches;
    /// an older stored value may end with a slash, while the version has it trimmed).
    /// </summary>
    protected bool IsAuthorizedForNewVersie(
        EnkelvoudigInformatieObjectVersie versie,
        bool informatieObjectTypeChanged,
        EnkelvoudigInformatieObject existingEnkelvoudigInformatieObject
    ) =>
        _authorizationContext.IsAuthorized(
            informatieObjectTypeChanged ? versie.InformatieObjectType : existingEnkelvoudigInformatieObject.LatestInformatieObjectType,
            versie.Vertrouwelijkheidaanduiding,
            AuthorizationScopes.Documenten.Update
        );

    // TODO: Remove when the database is fully migrated (all versions have an informatieobjecttype of their own)
    /// <summary>
    /// Historic versions that are not yet backfilled have no informatieobjecttype of their own and fall back on the type of the document. Stamp them with the
    /// current type, so they keep it after the type of the document is changed (saved with the next SaveChanges, so in the same transaction).
    /// </summary>
    protected static async Task StampNotBackfilledVersiesAsync(
        DrcDbContext context,
        Guid enkelvoudigInformatieObjectId,
        string existingInformatieObjectType,
        CancellationToken cancellationToken
    )
    {
        var notBackfilledVersies = await context
            .EnkelvoudigInformatieObjectVersies.Where(v =>
                v.EnkelvoudigInformatieObjectId == enkelvoudigInformatieObjectId && v.InformatieObjectType == null
            )
            .ToListAsync(cancellationToken);

        foreach (var notBackfilledVersie in notBackfilledVersies)
        {
            notBackfilledVersie.InformatieObjectType = existingInformatieObjectType;
        }
    }

    /// <summary>
    /// Count cache key per rsin, authorization and filter; the filter type keeps resources and API versions apart.
    /// </summary>
    protected string GetCountCacheKey<TFilter>(TFilter filter) =>
        ObjectHasher.ComputeSha1Hash(
            new
            {
                Rsin = _rsin,
                Authorization = _authorizationContext.Authorization.GetCacheKeyFingerprint(),
                Filter = typeof(TFilter).FullName,
                Value = filter,
            }
        );

    /// <summary>
    /// Page-anchor cache key per rsin, authorization, page and filter.
    /// </summary>
    protected string GetPageAnchorCacheKey<TFilter>(TFilter filter, int page) =>
        $"anchors:{_rsin}:{_authorizationContext.Authorization.GetCacheKeyFingerprint()}:{page}:{ObjectHasher.ComputeSha1Hash(new { Filter = typeof(TFilter).FullName, Value = filter })}";

    private static Resource GetEntityResource(IInformatieObjectEntity informatieObjectEntity) =>
        informatieObjectEntity switch
        {
            EnkelvoudigInformatieObject => Resource.enkelvoudiginformatieobject,
            GebruiksRecht => Resource.gebruiksrechten,
            Verzending => Resource.verzending,
            _ => throw new ArgumentException(null, nameof(informatieObjectEntity)),
        };

    public async Task SendNotificationAsync(Actie actie, EnkelvoudigInformatieObject informatieObject, CancellationToken cancellationToken)
    {
        var hoofdObject = _uriService.GetUri(informatieObject);

        await SendNotificationAsync(
            new Notification
            {
                HoodfObject = hoofdObject,
                Kanaal = Kanaal.documenten.ToString(),
                Resource = Resource.enkelvoudiginformatieobject.ToString(),
                ResourceUrl = hoofdObject,
                Actie = actie.ToString(),
                Kenmerken = await _documentKenmerkenResolver.GetKenmerkenAsync(informatieObject, cancellationToken),
                Rsin = informatieObject.Owner,
            },
            cancellationToken
        );
    }

    public async Task SendNotificationAsync<TInformatieObjectEntity>(
        Actie actie,
        TInformatieObjectEntity informatieObjectEntity,
        CancellationToken cancellationToken
    )
        where TInformatieObjectEntity : IInformatieObjectEntity, IUrlEntity
    {
        var hoofdObject = _uriService.GetUri(informatieObjectEntity.InformatieObject);
        var resourceUrl = _uriService.GetUri(informatieObjectEntity);

        await SendNotificationAsync(
            new Notification
            {
                HoodfObject = hoofdObject,
                Kanaal = Kanaal.documenten.ToString(),
                Resource = GetEntityResource(informatieObjectEntity).ToString(),
                ResourceUrl = resourceUrl,
                Actie = actie.ToString(),
                Kenmerken = await _documentKenmerkenResolver.GetKenmerkenAsync(informatieObjectEntity.InformatieObject, cancellationToken),
                Rsin = informatieObjectEntity.InformatieObject.Owner,
            },
            cancellationToken
        );
    }

    private async Task SendNotificationAsync(Notification notification, CancellationToken cancellationToken)
    {
        if (!_applicationConfiguration.DontSendNotificaties)
        {
            await _notificatieService.NotifyAsync(notification, cancellationToken);
        }
        else
        {
            _logger.LogDebug("Warning: Notifications are disabled. Notification {@Notification} will not be sent.", notification);
        }
    }
}
