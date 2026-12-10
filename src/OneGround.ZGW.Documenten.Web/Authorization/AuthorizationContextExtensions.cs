using System;
using System.Linq;
using OneGround.ZGW.Common.DataModel;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Documenten.DataModel;

namespace OneGround.ZGW.Documenten.Web.Authorization;

public static class AuthorizationContextExtensions
{
    public static bool IsAuthorized(this AuthorizationContext context, EnkelvoudigInformatieObjectVersie informatieObject)
    {
        // The informatieobjecttype lives on the version (a historic version can have another type than the latest one).
        // TODO: Remove the fallback to LatestInformatieObjectType when the database is fully migrated (versie.InformatieObjectType is always filled)
        return context.IsAuthorized(
            informatieObject.InformatieObjectType ?? informatieObject.InformatieObject.LatestInformatieObjectType,
            informatieObject.Vertrouwelijkheidaanduiding,
            context.RequestedScopes
        );
    }

    public static bool IsAuthorized(this AuthorizationContext context, EnkelvoudigInformatieObject informatieObject)
    {
        return context.IsAuthorized(
            informatieObject.LatestInformatieObjectType,
            informatieObject.LatestEnkelvoudigInformatieObjectVersie.Vertrouwelijkheidaanduiding,
            context.RequestedScopes
        );
    }

    public static bool IsAuthorized(this AuthorizationContext context, EnkelvoudigInformatieObject informatieObject, params string[] scopes)
    {
        return context.IsAuthorized(
            informatieObject.LatestInformatieObjectType,
            informatieObject.LatestEnkelvoudigInformatieObjectVersie.Vertrouwelijkheidaanduiding,
            scopes
        );
    }

    public static bool IsAuthorized(
        this AuthorizationContext context,
        string informatieObjectType,
        VertrouwelijkheidAanduiding? vertrouwelijkheidAanduiding,
        params string[] scopes
    )
    {
        if (string.IsNullOrEmpty(informatieObjectType))
            throw new ArgumentNullException(nameof(informatieObjectType));

        if (scopes.Length == 0)
            throw new ArgumentNullException(nameof(scopes));

        if (context.Authorization.HasAllAuthorizations)
            return true;

        vertrouwelijkheidAanduiding ??= VertrouwelijkheidAanduiding.nullvalue;

        return context
            .Authorization.Authorizations.Where(a => a.InformatieObjectType == informatieObjectType)
            .Where(a => a.MaximumVertrouwelijkheidAanduiding >= (int)vertrouwelijkheidAanduiding)
            .Any(a => scopes.Any(s => a.Scopes.Contains(s)));
    }
}
