using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using OneGround.ZGW.Common.DataModel;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.IntegrationTests.Common;
using OneGround.ZGW.Zaken.DataModel;
using Xunit;

namespace OneGround.ZGW.Zaken.WebApi.IntegrationTests;

/// <summary>
/// Which zaken a client gets, decided by the API's query handlers from the authorizations its resolver returned.
/// </summary>
[Collection(ZakenApiCollection.Name)]
public class ZaakTypeAuthorizationTests(ZakenApiFixture fixture) : ZakenApiTestBase(fixture)
{
    [Fact]
    public async Task Zaken_are_only_listed_for_the_zaaktypes_the_client_is_authorized_for()
    {
        const string rsin = TestRsins.B;
        var zaakId = await SeedZaakAsync(rsin, ZaakTypes.A);

        var zakenForB = await GetAllZakenAsync(NewClient(ZaakTypes.B, AuthorizationScopes.Zaken.Read), rsin, zaakId);
        var zakenForA = await GetAllZakenAsync(NewClient(ZaakTypes.A, AuthorizationScopes.Zaken.Read), rsin, zaakId);

        Assert.Empty(zakenForB);
        var zaak = Assert.Single(zakenForA);
        Assert.EndsWith($"/zaken/{zaakId}", zaak.Value<string>("url"));
        Assert.Equal(ZaakTypes.A, zaak.Value<string>("zaaktype"));
    }

    [Fact]
    public async Task Zaken_above_the_clients_maximum_vertrouwelijkheidaanduiding_are_not_listed()
    {
        const string rsin = TestRsins.C;
        var zaakId = await SeedZaakAsync(rsin, ZaakTypes.A, VertrouwelijkheidAanduiding.geheim);

        var belowMaximum = await GetAllZakenAsync(
            NewClient(ZaakTypes.A, AuthorizationScopes.Zaken.Read, VertrouwelijkheidAanduiding.vertrouwelijk),
            rsin,
            zaakId
        );
        var atMaximum = await GetAllZakenAsync(
            NewClient(ZaakTypes.A, AuthorizationScopes.Zaken.Read, VertrouwelijkheidAanduiding.geheim),
            rsin,
            zaakId
        );

        Assert.Empty(belowMaximum);
        Assert.Single(atMaximum);
    }

    [Fact]
    public async Task Client_with_all_authorizations_gets_zaken_of_every_zaaktype()
    {
        const string rsin = TestRsins.D;
        var zaakIdA = await SeedZaakAsync(rsin, ZaakTypes.A, VertrouwelijkheidAanduiding.zeer_geheim);
        var zaakIdB = await SeedZaakAsync(rsin, ZaakTypes.B, VertrouwelijkheidAanduiding.zeer_geheim);

        var zaken = await GetAllZakenAsync(ZrcClients.WithAllAuthorizations(Factory), rsin, zaakIdA, zaakIdB);

        Assert.Equal([ZaakTypes.A, ZaakTypes.B], zaken.Select(z => z.Value<string>("zaaktype")).Order());
    }

    [Fact]
    public async Task Zaken_of_another_organisation_are_not_listed()
    {
        var zaakId = await SeedZaakAsync(TestRsins.E, ZaakTypes.A);

        var zaken = await GetAllZakenAsync(ZrcClients.WithAllAuthorizations(Factory), TestRsins.F, zaakId);

        Assert.Empty(zaken);
    }

    [Fact]
    public async Task Zaak_of_a_zaaktype_the_client_is_not_authorized_for_is_forbidden()
    {
        const string rsin = TestRsins.G;
        var zaakId = await SeedZaakAsync(rsin, ZaakTypes.A);

        var responseForB = await Client.SendAsync(ZakenRequests.GetZaak(zaakId, NewClient(ZaakTypes.B, AuthorizationScopes.Zaken.Read), rsin));
        var responseForA = await Client.SendAsync(ZakenRequests.GetZaak(zaakId, NewClient(ZaakTypes.A, AuthorizationScopes.Zaken.Read), rsin));

        Assert.Equal(HttpStatusCode.Forbidden, responseForB.StatusCode);
        Assert.Equal(HttpStatusCode.OK, responseForA.StatusCode);
    }

    /// <summary>
    /// Lists the zaken the client gets, narrowed to the ones this test seeded: the database is shared by every test class
    /// in the collection, so other tests may have seeded zaken under the same RSIN.
    /// </summary>
    private async Task<JToken[]> GetAllZakenAsync(string clientId, string rsin, params Guid[] seededZaakIds)
    {
        var response = await Client.SendAsync(ZakenRequests.GetAllZaken(clientId, rsin));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JObject.Parse(await response.Content.ReadAsStringAsync());

        return body["results"]!.Where(zaak => seededZaakIds.Any(id => zaak.Value<string>("url")!.EndsWith($"/zaken/{id}"))).ToArray();
    }

    private async Task<Guid> SeedZaakAsync(
        string rsin,
        string zaakType,
        VertrouwelijkheidAanduiding vertrouwelijkheidAanduiding = VertrouwelijkheidAanduiding.openbaar
    )
    {
        using var scope = Factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ZrcDbContext>();

        var zaak = new Zaak
        {
            Id = Guid.NewGuid(),
            Owner = rsin,
            Bronorganisatie = rsin,
            VerantwoordelijkeOrganisatie = rsin,
            Identificatie = $"ZAAK-{Guid.NewGuid():N}",
            Zaaktype = zaakType,
            Startdatum = DateOnly.FromDateTime(DateTime.UtcNow),
            Communicatiekanaal = "",
            Selectielijstklasse = "",
            VertrouwelijkheidAanduiding = vertrouwelijkheidAanduiding,
        };

        context.Zaken.Add(zaak);
        await context.SaveChangesAsync();

        return zaak.Id;
    }
}
