using System.Threading;
using System.Threading.Tasks;
using OneGround.ZGW.Catalogi.DataModel;
using OneGround.ZGW.Catalogi.Web.Services;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.HandlerTests;

/// <summary>
/// The update and delete events were added to the interface later: an implementation that only knows the created event must keep working.
/// </summary>
public class CatalogEventServiceDefaultsTests
{
    private sealed class OnlyCreated : ICatalogEventService
    {
        public Task OnCatalogCreatedAsync(Catalogus catalogus, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    [Fact]
    public async Task UpdatedAndDeleted_DoNothingByDefault()
    {
        ICatalogEventService sut = new OnlyCreated();

        await sut.OnCatalogUpdatedAsync("OLD", new Catalogus(), CancellationToken.None);
        await sut.OnCatalogDeletedAsync(new Catalogus(), CancellationToken.None);
    }
}
