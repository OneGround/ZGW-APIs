using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.IntegrationTests.Common;
using Xunit;

namespace OneGround.ZGW.Notificaties.WebApi.IntegrationTests;

/// <summary>
/// The stored auth of an abonnement is sent to its callback, so it never follows a change of callbackUrl.
/// </summary>
[Collection(NotificatiesApiCollection.Name)]
public class AbonnementCallbackUrlTests
{
    private const string OwnRsin = TestRsins.B;
    private const string OtherCallbackUrl = "https://other.integrationtest.invalid/callback";

    private readonly NotificatiesWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AbonnementCallbackUrlTests(NotificatiesApiFixture fixture)
    {
        _factory = fixture.Factory;
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Partial_update_of_callbackUrl_without_auth_is_rejected_and_changes_nothing()
    {
        var kanaal = await NotificatiesSeed.KanaalAsync(_factory, "bron");
        var own = await NotificatiesSeed.AbonnementAsync(_factory, OwnRsin, kanaal);
        var clientId = NrcClients.Authorized(_factory, AuthorizationScopes.Notificaties.Consume);

        var response = await _client.SendAsync(
            NotificatiesRequests.PartialUpdateAbonnement(own.Id, new { callbackUrl = OtherCallbackUrl }, clientId, OwnRsin)
        );

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, await NotificatiesRequests.DescribeAsync(response));
        var stored = await NotificatiesSeed.FindAbonnementAsync(_factory, own.Id);
        Assert.Equal(own.CallbackUrl, stored.CallbackUrl);
        Assert.Equal(own.Auth, stored.Auth);
    }

    [Fact]
    public async Task Update_of_callbackUrl_that_keeps_the_stored_auth_is_rejected()
    {
        var kanaal = await NotificatiesSeed.KanaalAsync(_factory, "bron");
        var own = await NotificatiesSeed.AbonnementAsync(_factory, OwnRsin, kanaal);
        var clientId = NrcClients.Authorized(_factory, AuthorizationScopes.Notificaties.Consume);

        var response = await _client.SendAsync(
            NotificatiesRequests.PartialUpdateAbonnement(own.Id, new { callbackUrl = OtherCallbackUrl, auth = own.Auth }, clientId, OwnRsin)
        );

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, await NotificatiesRequests.DescribeAsync(response));
        Assert.Equal(own.CallbackUrl, (await NotificatiesSeed.FindAbonnementAsync(_factory, own.Id)).CallbackUrl);
    }

    [Fact]
    public async Task Partial_update_of_callbackUrl_with_new_auth_succeeds()
    {
        var kanaal = await NotificatiesSeed.KanaalAsync(_factory, "bron");
        var own = await NotificatiesSeed.AbonnementAsync(_factory, OwnRsin, kanaal);
        var clientId = NrcClients.Authorized(_factory, AuthorizationScopes.Notificaties.Consume);
        var newAuth = NotificatiesSeed.NewAuth();

        var response = await _client.SendAsync(
            NotificatiesRequests.PartialUpdateAbonnement(own.Id, new { callbackUrl = OtherCallbackUrl, auth = newAuth }, clientId, OwnRsin)
        );

        Assert.True(response.StatusCode == HttpStatusCode.OK, await NotificatiesRequests.DescribeAsync(response));
        var stored = await NotificatiesSeed.FindAbonnementAsync(_factory, own.Id);
        Assert.Equal(OtherCallbackUrl, stored.CallbackUrl);
        Assert.Equal(newAuth, stored.Auth);
    }

    [Fact]
    public async Task Partial_update_without_callbackUrl_change_keeps_the_stored_auth()
    {
        var kanaal = await NotificatiesSeed.KanaalAsync(_factory, "bron");
        var own = await NotificatiesSeed.AbonnementAsync(_factory, OwnRsin, kanaal);
        var clientId = NrcClients.Authorized(_factory, AuthorizationScopes.Notificaties.Consume);

        var response = await _client.SendAsync(
            NotificatiesRequests.PartialUpdateAbonnement(own.Id, new { callbackUrl = own.CallbackUrl }, clientId, OwnRsin)
        );

        Assert.True(response.StatusCode == HttpStatusCode.OK, await NotificatiesRequests.DescribeAsync(response));
        Assert.Equal(own.Auth, (await NotificatiesSeed.FindAbonnementAsync(_factory, own.Id)).Auth);
    }
}
