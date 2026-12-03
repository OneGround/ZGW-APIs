using OneGround.ZGW.Common.Constants;
using OneGround.ZGW.Common.Web.Authorization;

namespace OneGround.ZGW.Catalogi.Web.Authorization;

/// <summary>
/// Scope of the read actions of the Catalogi API from version 1.3.0 onwards (business rule ztc-014): a request with the scope <c>zaken.lezen</c> or
/// <c>documenten.lezen</c> (the ZRC and DRC consulting the ZTC) is handled as if the scope <c>catalogi.lezen</c> was used.
/// </summary>
public class ReadScopeAttribute : BaseScopeAttribute
{
    public ReadScopeAttribute()
        : base(ServiceRoleName.ZTC, AuthorizationScopes.Catalogi.Read, AuthorizationScopes.Zaken.Read, AuthorizationScopes.Documenten.Read) { }
}
