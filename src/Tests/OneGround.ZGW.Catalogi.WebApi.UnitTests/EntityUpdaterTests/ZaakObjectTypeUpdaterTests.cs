using System;
using OneGround.ZGW.Catalogi.DataModel;
using OneGround.ZGW.Catalogi.Web.Handlers.v1.EntityUpdaters;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.EntityUpdaterTests;

public class ZaakObjectTypeUpdaterTests
{
    private readonly ZaakObjectTypeUpdater _sut = new();

    [Fact]
    public void Update_CopiesTheBeginGeldigheidOfTheRequest()
    {
        var source = new ZaakObjectType { BeginGeldigheid = new DateOnly(2020, 1, 2), ObjectType = "old" };
        var request = new ZaakObjectType { BeginGeldigheid = new DateOnly(2021, 5, 6), ObjectType = "new" };

        _sut.Update(request, source);

        Assert.Equal(new DateOnly(2021, 5, 6), source.BeginGeldigheid);
        Assert.Equal("new", source.ObjectType);
    }

    [Fact]
    public void Update_KeepsTheBeginGeldigheidWhenTheRequestHasNone()
    {
        // The v1.4 request has an optional beginGeldigheid (deprecated): a missing one maps to the default date and must not overwrite the stored one
        var source = new ZaakObjectType { BeginGeldigheid = new DateOnly(2020, 1, 2) };
        var request = new ZaakObjectType { ObjectType = "new" };

        _sut.Update(request, source);

        Assert.Equal(new DateOnly(2020, 1, 2), source.BeginGeldigheid);
        Assert.Equal("new", source.ObjectType);
    }
}
