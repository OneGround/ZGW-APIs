using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.DataModel;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.IntegrationTests.Common;
using OneGround.ZGW.Zaken.DataModel;
using OneGround.ZGW.Zaken.Web.Controllers;
using Xunit;
using AutorisatieResponseDto = OneGround.ZGW.Autorisaties.Contracts.v1.Responses.AutorisatieResponseDto;
using V1Routes = OneGround.ZGW.Zaken.Web.Contracts.v1.ApiRoutes;

namespace OneGround.ZGW.Zaken.WebApi.IntegrationTests;

/// <summary>
/// Setting or changing the hoofdzaak of a zaak requires authorization for the hoofdzaak, as for the zaak itself.
/// </summary>
[Collection(ZakenApiCollection.Name)]
public class ZaakHoofdzaakTests(ZakenApiFixture fixture) : ZakenApiTestBase(fixture)
{
    private const string Rsin = TestRsins.A;

    public static TheoryData<string> ApiVersions => [Api.LatestVersion_1_0, Api.LatestVersion_1_2, Api.LatestVersion_1_5, Api.LatestVersion_1_7];

    [Theory]
    [MemberData(nameof(ApiVersions))]
    public async Task Creating_a_zaak_under_a_hoofdzaak_the_client_is_not_authorized_for_is_refused_as_if_the_hoofdzaak_did_not_exist(
        string apiVersion
    )
    {
        var hoofdzaak = await ZakenSeed.SeedZaakAsync(Factory, ZaakTypes.A);
        var body = ZaakBody(ZaakTypes.B, hoofdzaak.Id);

        var response = await CreateZaakAsync(body, ClientFor(ZaakTypes.B), apiVersion);

        await AssertHoofdzaakRefusedAsync(response, ErrorCode.NoMatch);
        Assert.False(await ZaakExistsAsync(body.Value<string>("identificatie")));
    }

    [Theory]
    [MemberData(nameof(ApiVersions))]
    public async Task Refusing_an_unauthorized_hoofdzaak_answers_the_same_as_a_hoofdzaak_that_does_not_exist(string apiVersion)
    {
        var hoofdzaak = await ZakenSeed.SeedZaakAsync(Factory, ZaakTypes.A);
        var clientId = ClientFor(ZaakTypes.B);

        var unauthorized = await CreateZaakAsync(ZaakBody(ZaakTypes.B, hoofdzaak.Id), clientId, apiVersion);
        var missing = await CreateZaakAsync(ZaakBody(ZaakTypes.B, Guid.NewGuid()), clientId, apiVersion);

        Assert.Equal(missing.StatusCode, unauthorized.StatusCode);
        Assert.Equal(InvalidParams(await missing.Content.ReadAsStringAsync()), InvalidParams(await unauthorized.Content.ReadAsStringAsync()));
    }

    [Theory]
    [MemberData(nameof(ApiVersions))]
    public async Task Setting_a_hoofdzaak_the_client_is_not_authorized_for_on_an_update_is_refused(string apiVersion)
    {
        var hoofdzaak = await ZakenSeed.SeedZaakAsync(Factory, ZaakTypes.A);
        var zaak = await ZakenSeed.SeedZaakAsync(Factory, ZaakTypes.B);

        var response = await PatchZaakAsync(
            zaak.Id,
            new { hoofdzaak = ZakenEndpointRequests.ZaakUrl(hoofdzaak.Id) },
            ClientFor(ZaakTypes.B),
            apiVersion
        );

        await AssertHoofdzaakRefusedAsync(response, ErrorCode.NoMatch);
        Assert.Null(await HoofdzaakIdOfAsync(zaak.Id));
    }

    [Theory]
    [MemberData(nameof(ApiVersions))]
    public async Task Setting_a_hoofdzaak_the_client_is_not_authorized_for_on_a_full_update_is_refused(string apiVersion)
    {
        var hoofdzaak = await ZakenSeed.SeedZaakAsync(Factory, ZaakTypes.A);
        var zaak = await ZakenSeed.SeedZaakAsync(Factory, ZaakTypes.B);

        var response = await PutZaakAsync(zaak.Id, ZaakBody(ZaakTypes.B, hoofdzaak.Id, zaak.Identificatie), ClientFor(ZaakTypes.B), apiVersion);

        await AssertHoofdzaakRefusedAsync(response, ErrorCode.NoMatch);
        Assert.Null(await HoofdzaakIdOfAsync(zaak.Id));
    }

    [Theory]
    [MemberData(nameof(ApiVersions))]
    public async Task Creating_a_zaak_under_a_hoofdzaak_above_the_clients_vertrouwelijkheidaanduiding_is_refused(string apiVersion)
    {
        var hoofdzaak = await ZakenSeed.SeedZaakAsync(Factory, ZaakTypes.A, VertrouwelijkheidAanduiding.geheim);
        var body = ZaakBody(ZaakTypes.B, hoofdzaak.Id);

        var response = await CreateZaakAsync(body, ClientUpTo(VertrouwelijkheidAanduiding.openbaar, ZaakTypes.A, ZaakTypes.B), apiVersion);

        await AssertHoofdzaakRefusedAsync(response, ErrorCode.NoMatch);
        Assert.False(await ZaakExistsAsync(body.Value<string>("identificatie")));
    }

    [Theory]
    [MemberData(nameof(ApiVersions))]
    public async Task Creating_a_deelzaak_under_an_authorized_hoofdzaak_saves_the_link_whatever_the_deelzaaktypen_of_its_zaaktype(string apiVersion)
    {
        var hoofdzaak = await ZakenSeed.SeedZaakAsync(Factory, ZaakTypes.A);
        var body = ZaakBody(ZaakTypes.B, hoofdzaak.Id);

        var response = await CreateZaakAsync(body, ClientFor(ZaakTypes.A, ZaakTypes.B), apiVersion);

        Assert.True(response.StatusCode == HttpStatusCode.Created, await ZakenEndpointRequests.DescribeAsync(response));
        Assert.Equal(hoofdzaak.Id, await HoofdzaakIdOfAsync(body.Value<string>("identificatie")));
    }

    [Theory]
    [MemberData(nameof(ApiVersions))]
    public async Task Updating_a_deelzaak_without_changing_its_hoofdzaak_does_not_check_the_hoofdzaak_authorization_again(string apiVersion)
    {
        var hoofdzaak = await ZakenSeed.SeedZaakAsync(Factory, ZaakTypes.A);
        var deelzaak = await ZakenSeed.SeedZaakAsync(Factory, ZaakTypes.B, hoofdzaakId: hoofdzaak.Id);

        var response = await PatchZaakAsync(deelzaak.Id, new { omschrijving = "Bijgewerkt" }, ClientFor(ZaakTypes.B), apiVersion);

        Assert.True(response.IsSuccessStatusCode, await ZakenEndpointRequests.DescribeAsync(response));
        Assert.Equal(hoofdzaak.Id, await HoofdzaakIdOfAsync(deelzaak.Id));
    }

    private string ClientFor(params string[] zaakTypes) => ClientUpTo(VertrouwelijkheidAanduiding.zeer_geheim, zaakTypes);

    private string ClientUpTo(VertrouwelijkheidAanduiding maxVertrouwelijkheidaanduiding, params string[] zaakTypes)
    {
        var clientId = ZrcClients.NewClientId();
        Factory.AutorisatiesApi.Grant(
            clientId,
            zaakTypes
                .Select(zaakType => new AutorisatieResponseDto
                {
                    Component = "zrc",
                    Scopes = ZrcClients.AllScopes,
                    ZaakType = zaakType,
                    MaxVertrouwelijkheidaanduiding = maxVertrouwelijkheidaanduiding.ToString(),
                })
                .ToArray()
        );

        return clientId;
    }

    private static JObject ZaakBody(string zaakType, Guid hoofdzaakId, string identificatie = null)
    {
        var body = JObject.FromObject(ZakenEndpointRequests.Zaak(Rsin, zaakType, VertrouwelijkheidAanduiding.openbaar, identificatie));
        body["hoofdzaak"] = ZakenEndpointRequests.ZaakUrl(hoofdzaakId);

        return body;
    }

    private Task<HttpResponseMessage> CreateZaakAsync(JObject body, string clientId, string apiVersion)
    {
        return Client.SendAsync(ZakenEndpointRequests.Create(HttpMethod.Post, "/" + V1Routes.Zaken.Create, apiVersion, clientId, Rsin, body));
    }

    private Task<HttpResponseMessage> PatchZaakAsync(Guid zaakId, object body, string clientId, string apiVersion)
    {
        var path = "/" + V1Routes.Zaken.Update.Replace("{id}", zaakId.ToString());

        return Client.SendAsync(ZakenEndpointRequests.Create(HttpMethod.Patch, path, apiVersion, clientId, Rsin, body));
    }

    private Task<HttpResponseMessage> PutZaakAsync(Guid zaakId, JObject body, string clientId, string apiVersion)
    {
        var path = "/" + V1Routes.Zaken.Update.Replace("{id}", zaakId.ToString());

        return Client.SendAsync(ZakenEndpointRequests.Create(HttpMethod.Put, path, apiVersion, clientId, Rsin, body));
    }

    private static async Task AssertHoofdzaakRefusedAsync(HttpResponseMessage response, string code)
    {
        var description = await ZakenEndpointRequests.DescribeAsync(response);

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, description);
        Assert.Contains(("hoofdzaak", code), InvalidParams(await response.Content.ReadAsStringAsync()));
    }

    private static (string Name, string Code)[] InvalidParams(string body)
    {
        var invalidParams = JObject.Parse(body)["invalidParams"] as JArray ?? [];

        return invalidParams.Select(p => (p.Value<string>("name"), p.Value<string>("code"))).ToArray();
    }

    private async Task<bool> ZaakExistsAsync(string identificatie)
    {
        using var scope = Factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ZrcDbContext>();

        return await context.Zaken.AnyAsync(z => z.Identificatie == identificatie && z.Owner == Rsin);
    }

    private async Task<Guid?> HoofdzaakIdOfAsync(Guid zaakId)
    {
        using var scope = Factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ZrcDbContext>();

        return await context.Zaken.Where(z => z.Id == zaakId).Select(z => z.HoofdzaakId).SingleAsync();
    }

    private async Task<Guid?> HoofdzaakIdOfAsync(string identificatie)
    {
        using var scope = Factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ZrcDbContext>();

        return await context.Zaken.Where(z => z.Identificatie == identificatie && z.Owner == Rsin).Select(z => z.HoofdzaakId).SingleAsync();
    }
}
