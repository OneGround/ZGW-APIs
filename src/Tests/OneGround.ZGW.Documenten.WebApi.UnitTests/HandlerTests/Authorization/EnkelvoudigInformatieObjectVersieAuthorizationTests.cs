using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Documenten.DataModel;
using OneGround.ZGW.Documenten.Web.Authorization;
using Xunit;
using static OneGround.ZGW.Documenten.WebApi.UnitTests.HandlerTests.Authorization.DrcAuthorizationTestSupport;
using VertrouwelijkheidAanduiding = OneGround.ZGW.Common.DataModel.VertrouwelijkheidAanduiding;

namespace OneGround.ZGW.Documenten.WebApi.UnitTests.HandlerTests.Authorization;

/// <summary>
/// The informatieobjecttype lives on the version, so reading a specific (historic) version is authorized on the type of that version,
/// not on the latest type kept on the parent.
/// </summary>
public class EnkelvoudigInformatieObjectVersieAuthorizationTests
{
    private static readonly string[] ReadScopes = [AuthorizationScopes.Documenten.Read];

    private static EnkelvoudigInformatieObjectVersie HistoricVersie(string versieType, string latestType) =>
        new()
        {
            InformatieObjectType = versieType,
            Vertrouwelijkheidaanduiding = VertrouwelijkheidAanduiding.openbaar,
            InformatieObject = new EnkelvoudigInformatieObject { LatestInformatieObjectType = latestType },
        };

    private static AuthorizationContext ClientWith(string type) =>
        Client(ReadScopes, Permission(type, VertrouwelijkheidAanduiding.zeer_geheim, AuthorizationScopes.Documenten.Read)).AuthorizationContext;

    [Fact]
    public void A_historic_version_is_authorized_on_its_own_type()
    {
        var versie = HistoricVersie(versieType: TypeA, latestType: TypeB);

        Assert.True(ClientWith(TypeA).IsAuthorized(versie));
    }

    [Fact]
    public void A_historic_version_is_not_authorized_on_the_latest_type_of_the_parent()
    {
        var versie = HistoricVersie(versieType: TypeA, latestType: TypeB);

        Assert.False(ClientWith(TypeB).IsAuthorized(versie));
    }

    [Fact]
    public void A_version_without_type_falls_back_to_the_latest_type_of_the_parent()
    {
        // Not yet migrated data: versie.InformatieObjectType is still null
        var versie = HistoricVersie(versieType: null, latestType: TypeB);

        Assert.True(ClientWith(TypeB).IsAuthorized(versie));
        Assert.False(ClientWith(TypeA).IsAuthorized(versie));
    }
}
