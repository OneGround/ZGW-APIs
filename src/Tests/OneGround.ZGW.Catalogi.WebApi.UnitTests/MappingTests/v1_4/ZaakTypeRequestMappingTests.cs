using System;
using System.Collections.Generic;
using MapsterMapper;
using OneGround.ZGW.Catalogi.DataModel;
using Xunit;
using V13Request = OneGround.ZGW.Catalogi.Contracts.v1._3.Requests;
using V14 = OneGround.ZGW.Catalogi.Contracts.v1._4.Responses;
using V14Request = OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.MappingTests.v1_4;

/// <summary>
/// The v1.4 request of a zaaktype is the v1.3 request (with an optional deelzaaktypen), so it has to map like the v1.3 request. A zaaktype without
/// deelzaaktypen is returned with an empty collection.
/// </summary>
public class ZaakTypeRequestMappingTests : IDisposable
{
    private readonly ZtcMapperTestHost _host = new();
    private IMapper Mapper => _host.Mapper;

    public void Dispose() => _host.Dispose();

    private static ZaakType CreateZaakType(List<ZaakTypeDeelZaakType> deelZaakTypen) =>
        new()
        {
            Id = Guid.NewGuid(),
            Identificatie = "ZT",
            Catalogus = new Catalogus { Id = Guid.NewGuid() },
            BeginGeldigheid = new DateOnly(2020, 1, 2),
            VersieDatum = new DateOnly(2020, 1, 6),
            StatusTypen = [],
            RolTypen = [],
            ResultaatTypen = [],
            Eigenschappen = [],
            ZaakObjectTypen = [],
            ZaakTypeGerelateerdeZaakTypen = [],
            ZaakTypeInformatieObjectTypen = [],
            ZaakTypeBesluitTypen = [],
            ZaakTypeDeelZaakTypen = deelZaakTypen,
        };

    [Fact]
    public void Request_maps_to_the_entity_like_the_v1_3_request()
    {
        var result = Mapper.Map<ZaakType>(
            new V14Request.ZaakTypeRequestDto
            {
                Identificatie = "ZT",
                BeginGeldigheid = "2020-01-02",
                VersieDatum = "2020-01-06",
                DeelZaakTypen = null,
            }
        );
        var resultV13 = Mapper.Map<ZaakType>(
            new V13Request.ZaakTypeRequestDto
            {
                Identificatie = "ZT",
                BeginGeldigheid = "2020-01-02",
                VersieDatum = "2020-01-06",
                DeelZaakTypen = [],
            }
        );

        Assert.Equal("ZT", result.Identificatie);
        Assert.Equal(new DateOnly(2020, 1, 2), result.BeginGeldigheid);
        Assert.Equal(resultV13.BeginGeldigheid, result.BeginGeldigheid);
        Assert.Empty(result.ZaakTypeDeelZaakTypen); // the deelzaaktypen are written by the handler, not by the mapping
    }

    [Fact]
    public void Patch_request_maps_from_the_entity_like_the_v1_3_request()
    {
        var source = CreateZaakType([new ZaakTypeDeelZaakType { DeelZaakTypeIdentificatie = "DEEL" }]);

        var result = Mapper.Map<V14Request.ZaakTypeRequestDto>(source);

        Assert.Equal("ZT", result.Identificatie);
        Assert.Equal("2020-01-02", result.BeginGeldigheid);
        Assert.Equal(["DEEL"], result.DeelZaakTypen);
    }

    [Fact]
    public void Patch_request_of_a_zaaktype_without_deelzaaktypen_gives_an_empty_collection()
    {
        var source = CreateZaakType([]);

        Assert.Empty(Mapper.Map<V14Request.ZaakTypeRequestDto>(source).DeelZaakTypen);
    }

    [Fact]
    public void Response_of_a_zaaktype_without_deelzaaktypen_gives_an_empty_collection()
    {
        var source = CreateZaakType([]);

        var result = Mapper.Map<V14.ZaakTypeResponseDto>(source);

        Assert.NotNull(result.DeelZaakTypen);
        Assert.Empty(result.DeelZaakTypen);
    }
}
