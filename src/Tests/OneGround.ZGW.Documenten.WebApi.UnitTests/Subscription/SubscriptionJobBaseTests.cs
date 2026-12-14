using System;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OneGround.ZGW.Common.Authentication;
using OneGround.ZGW.Common.Constants;
using OneGround.ZGW.Common.CorrelationId;
using OneGround.ZGW.Common.Services;
using OneGround.ZGW.Documenten.Jobs.Subscription;
using Xunit;

namespace OneGround.ZGW.Documenten.WebApi.UnitTests.Subscription;

public class SubscriptionJobBaseTests
{
    private const string Rsin = "000000000";
    private const string ListenerUrl = "https://documentlistener.example.local/api";

    [Theory]
    [InlineData(ListenerUrl + "/v1/notificatie/" + Rsin)]
    [InlineData("HTTPS://DOCUMENTLISTENER.EXAMPLE.LOCAL/API/v1/notificatie/" + Rsin)]
    public void Own_callback_url_is_recognised(string callbackUrl)
    {
        Assert.True(CreateJob().Matches(callbackUrl, Rsin));
    }

    [Theory]
    [InlineData("https://attacker.example/cb?x=" + ListenerUrl)]
    [InlineData("https://attacker.example/cb?x=" + ListenerUrl + "/v1/notificatie/" + Rsin)]
    [InlineData(ListenerUrl + "/v1/notificatie/" + Rsin + "?x=1")]
    [InlineData(ListenerUrl + "/v1/notificatie/" + Rsin + "/extra")]
    [InlineData(ListenerUrl + "/v1/notificatie/111111111")]
    [InlineData(ListenerUrl)]
    [InlineData("https://documentlistener.example.local.attacker.example/api/v1/notificatie/" + Rsin)]
    [InlineData("")]
    [InlineData(null)]
    public void Other_callback_urls_are_not_recognised(string callbackUrl)
    {
        Assert.False(CreateJob().Matches(callbackUrl, Rsin));
    }

    [Fact]
    public void Callback_url_that_is_created_is_recognised()
    {
        var job = CreateJob();

        Assert.True(job.Matches(job.Callback(Rsin), Rsin));
    }

    private static TestJob CreateJob()
    {
        var serviceDiscovery = new Mock<IServiceDiscovery>();
        serviceDiscovery.Setup(s => s.GetApi(ServiceRoleName.DRC_LISTENER)).Returns(new Uri(ListenerUrl + "/"));

        return new TestJob(serviceDiscovery.Object);
    }

    private sealed class TestJob : SubscriptionJobBase<TestJob>
    {
        public TestJob(IServiceDiscovery serviceDiscovery)
            : base(
                NullLogger<TestJob>.Instance,
                Mock.Of<ICorrelationContextAccessor>(),
                Mock.Of<IOrganisationContextAccessor>(),
                Mock.Of<IOrganisationContextFactory>(),
                serviceDiscovery
            ) { }

        public bool Matches(string callbackUrl, string rsin) => IsDocumentListenerSubscription(callbackUrl, rsin);

        public string Callback(string rsin) => GetDocumentListenerCallbackUrl(rsin);
    }
}
