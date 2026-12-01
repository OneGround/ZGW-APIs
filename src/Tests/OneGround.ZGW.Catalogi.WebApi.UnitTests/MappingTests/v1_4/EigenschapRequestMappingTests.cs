using System;
using MapsterMapper;
using OneGround.ZGW.Catalogi.Contracts.v1;
using OneGround.ZGW.Catalogi.DataModel;
using Xunit;
using V13Request = OneGround.ZGW.Catalogi.Contracts.v1._3.Requests;
using V14Request = OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.MappingTests.v1_4;

/// <summary>
/// The v1.4 request of an eigenschap is the v1.3 request (with the extra check of the lengte, see the validator), so it has to map like the v1.3 request.
/// </summary>
public class EigenschapRequestMappingTests : IDisposable
{
    private readonly ZtcMapperTestHost _host = new();
    private IMapper Mapper => _host.Mapper;

    public void Dispose() => _host.Dispose();

    [Fact]
    public void Request_maps_to_the_entity_like_the_v1_3_request()
    {
        var specificatie = new EigenschapSpecificatieDto
        {
            Groep = "Groep",
            Formaat = "datum",
            Lengte = "8",
            Kardinaliteit = "1",
            Waardenverzameling = ["20220728"],
        };

        var result = Mapper.Map<Eigenschap>(
            new V14Request.EigenschapRequestDto
            {
                Naam = "Naam",
                BeginGeldigheid = "2020-01-02",
                Specificatie = specificatie,
            }
        );
        var resultV13 = Mapper.Map<Eigenschap>(
            new V13Request.EigenschapRequestDto
            {
                Naam = "Naam",
                BeginGeldigheid = "2020-01-02",
                Specificatie = specificatie,
            }
        );

        Assert.Equal("Naam", result.Naam);
        Assert.Equal(new DateOnly(2020, 1, 2), result.BeginGeldigheid);
        Assert.Equal(resultV13.BeginGeldigheid, result.BeginGeldigheid);
        Assert.Equal("8", result.Specificatie.Lengte);
        Assert.Equal(Formaat.datum, result.Specificatie.Formaat);
        Assert.Equal(["20220728"], result.Specificatie.Waardenverzameling);
    }

    [Fact]
    public void Patch_request_maps_from_the_entity_like_the_v1_3_request()
    {
        var source = new Eigenschap
        {
            Id = Guid.NewGuid(),
            Naam = "Naam",
            ZaakType = new ZaakType
            {
                Id = Guid.NewGuid(),
                Catalogus = new Catalogus { Id = Guid.NewGuid() },
            },
            BeginGeldigheid = new DateOnly(2020, 1, 2),
            Specificatie = new EigenschapSpecificatie
            {
                Formaat = Formaat.datum_tijd,
                Lengte = "14",
                Kardinaliteit = "1",
                Waardenverzameling = ["20220728134022"],
            },
        };

        var result = Mapper.Map<V14Request.EigenschapRequestDto>(source);
        var resultV13 = Mapper.Map<V13Request.EigenschapRequestDto>(source);

        Assert.Equal("Naam", result.Naam);
        Assert.Equal("2020-01-02", result.BeginGeldigheid);
        Assert.Equal(ZtcMapperTestHost.Resolved(source.ZaakType), result.ZaakType);
        Assert.Equal("14", result.Specificatie.Lengte);
        Assert.Equal("datum_tijd", result.Specificatie.Formaat);
        Assert.Equal(resultV13.ZaakType, result.ZaakType);
    }
}
