using System;
using MapsterMapper;
using OneGround.ZGW.Catalogi.DataModel;
using Xunit;
using V14Request = OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.MappingTests.v1_4;

/// <summary>
/// The v1.4 request of a zaakobjecttype is the v1.3 request with an optional beginGeldigheid, so it has to map like the v1.3 request.
/// </summary>
public class ZaakObjectTypeRequestMappingTests : IDisposable
{
    private readonly ZtcMapperTestHost _host = new();
    private IMapper Mapper => _host.Mapper;

    public void Dispose() => _host.Dispose();

    [Fact]
    public void Request_with_a_beginGeldigheid_maps_to_the_entity()
    {
        var result = Mapper.Map<ZaakObjectType>(
            new V14Request.ZaakObjectTypeRequestDto { ObjectType = "http://x/ot", BeginGeldigheid = "2020-01-02" }
        );

        Assert.Equal(new DateOnly(2020, 1, 2), result.BeginGeldigheid);
        Assert.Equal("http://x/ot", result.ObjectType);
    }

    [Fact]
    public void Request_without_a_beginGeldigheid_maps_to_the_default_date()
    {
        // The create handler derives it from the zaaktype and the updater keeps the stored one when it is the default
        var result = Mapper.Map<ZaakObjectType>(new V14Request.ZaakObjectTypeRequestDto { ObjectType = "http://x/ot", BeginGeldigheid = null });

        Assert.Equal(default, result.BeginGeldigheid);
    }

    [Fact]
    public void Patch_request_maps_from_the_entity()
    {
        var source = new ZaakObjectType
        {
            Id = Guid.NewGuid(),
            ObjectType = "http://x/ot",
            BeginGeldigheid = new DateOnly(2020, 1, 2),
            ZaakType = new ZaakType
            {
                Id = Guid.NewGuid(),
                Catalogus = new Catalogus { Id = Guid.NewGuid() },
            },
        };

        var result = Mapper.Map<V14Request.ZaakObjectTypeRequestDto>(source);

        Assert.Equal("2020-01-02", result.BeginGeldigheid);
        Assert.Equal("http://x/ot", result.ObjectType);
        Assert.Equal(ZtcMapperTestHost.Resolved(source.ZaakType), result.ZaakType);
    }
}
