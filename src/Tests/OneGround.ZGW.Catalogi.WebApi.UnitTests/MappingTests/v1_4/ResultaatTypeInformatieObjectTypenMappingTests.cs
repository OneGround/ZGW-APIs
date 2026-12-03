using System;
using System.Collections.Generic;
using System.Linq;
using MapsterMapper;
using OneGround.ZGW.Catalogi.DataModel;
using Xunit;
using V13Request = OneGround.ZGW.Catalogi.Contracts.v1._3.Requests;
using V14 = OneGround.ZGW.Catalogi.Contracts.v1._4.Responses;
using V14Request = OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.MappingTests.v1_4;

/// <summary>
/// In v1.4 a resultaattype is written with the omschrijvingen of both its besluittypen and its informatieobjecttypen, and read with both the urls (of the
/// types that exist within geldigheid) and the omschrijvingen (also of the informatieobjecttypen that are a soft reference as yet).
/// </summary>
public class ResultaatTypeInformatieObjectTypenMappingTests : IDisposable
{
    private readonly ZtcMapperTestHost _host = new();
    private IMapper Mapper => _host.Mapper;

    public void Dispose() => _host.Dispose();

    private static ResultaatType CreateResultaatType(
        List<ResultaatTypeInformatieObjectType> informatieObjectTypen,
        List<ResultaatTypeBesluitType> besluitTypen = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            ZaakType = new ZaakType
            {
                Id = Guid.NewGuid(),
                Catalogus = new Catalogus { Id = Guid.NewGuid() },
            },
            ResultaatTypeBesluitTypen = besluitTypen ?? [],
            ResultaatTypeInformatieObjectTypen = informatieObjectTypen,
        };

    [Fact]
    public void Response_gives_the_urls_of_the_resolved_types_and_the_omschrijvingen_of_all_of_them()
    {
        var resolved = new InformatieObjectType { Id = Guid.NewGuid(), Omschrijving = "Factuur" };
        var source = CreateResultaatType([
            new ResultaatTypeInformatieObjectType { InformatieObjectTypeOmschrijving = "Factuur", InformatieObjectType = resolved },
            new ResultaatTypeInformatieObjectType { InformatieObjectTypeOmschrijving = "Nog onbekend" },
        ]);

        var result = Mapper.Map<V14.ResultaatTypeResponseDto>(source);

        Assert.Equal([ZtcMapperTestHost.Resolved(resolved)], result.InformatieObjectTypen);
        Assert.Equal(["Factuur", "Nog onbekend"], result.InformatieObjectTypeOmschrijvingen);
    }

    [Fact]
    public void Response_gives_empty_lists_when_there_are_no_informatieobjecttypen_or_they_are_not_loaded()
    {
        Assert.Empty(Mapper.Map<V14.ResultaatTypeResponseDto>(CreateResultaatType([])).InformatieObjectTypen);
        Assert.Empty(Mapper.Map<V14.ResultaatTypeResponseDto>(CreateResultaatType([])).InformatieObjectTypeOmschrijvingen);

        var notLoaded = Mapper.Map<V14.ResultaatTypeResponseDto>(CreateResultaatType(null));
        Assert.Empty(notLoaded.InformatieObjectTypen);
        Assert.Empty(notLoaded.InformatieObjectTypeOmschrijvingen);
    }

    [Fact]
    public void Response_does_not_repeat_an_omschrijving()
    {
        var first = new InformatieObjectType { Id = Guid.NewGuid(), Omschrijving = "Factuur" };
        var second = new InformatieObjectType { Id = Guid.NewGuid(), Omschrijving = "Factuur" };
        var source = CreateResultaatType([
            new ResultaatTypeInformatieObjectType { InformatieObjectType = first },
            new ResultaatTypeInformatieObjectType { InformatieObjectType = second },
        ]);

        var result = Mapper.Map<V14.ResultaatTypeResponseDto>(source);

        Assert.Equal(2, result.InformatieObjectTypen.Count());
        Assert.Equal(["Factuur"], result.InformatieObjectTypeOmschrijvingen);
    }

    [Fact]
    public void Response_keeps_the_besluittypen_as_in_v1_3()
    {
        var besluitType = new BesluitType { Id = Guid.NewGuid(), Omschrijving = "Besluit" };
        var source = CreateResultaatType([], [new ResultaatTypeBesluitType { BesluitType = besluitType, BesluitTypeOmschrijving = "Besluit" }]);

        var result = Mapper.Map<V14.ResultaatTypeResponseDto>(source);

        Assert.Equal([ZtcMapperTestHost.Resolved(besluitType)], result.BesluitTypen);
        Assert.Equal(["Besluit"], result.BesluittypeOmschrijvingen);
    }

    [Fact]
    public void Patch_request_gives_the_omschrijvingen_of_all_informatieobjecttypen_also_the_soft_ones()
    {
        var source = CreateResultaatType([
            new ResultaatTypeInformatieObjectType
            {
                InformatieObjectTypeOmschrijving = "Factuur",
                InformatieObjectType = new InformatieObjectType { Id = Guid.NewGuid(), Omschrijving = "Factuur" },
            },
            new ResultaatTypeInformatieObjectType { InformatieObjectTypeOmschrijving = "Nog onbekend" },
        ]);

        var result = Mapper.Map<V14Request.ResultaatTypeRequestDto>(source);

        Assert.Equal(["Factuur", "Nog onbekend"], result.InformatieObjectTypen);
    }

    [Fact]
    public void Patch_request_keeps_the_besluittypen_and_the_dates_of_v1_3()
    {
        var source = CreateResultaatType([], [new ResultaatTypeBesluitType { BesluitType = new BesluitType(), BesluitTypeOmschrijving = "Besluit" }]);
        source.BeginGeldigheid = new DateOnly(2020, 1, 2);

        var result = Mapper.Map<V14Request.ResultaatTypeRequestDto>(source);

        Assert.Equal(["Besluit"], result.BesluitTypen);
        Assert.Equal("2020-01-02", result.BeginGeldigheid);
        Assert.Equal(ZtcMapperTestHost.Resolved(source.ZaakType), result.ZaakType);
    }

    [Fact]
    public void Request_maps_to_the_entity_like_the_v1_3_request_and_leaves_the_soft_lists_to_the_handlers()
    {
        var request = new V14Request.ResultaatTypeRequestDto
        {
            Omschrijving = "Toegekend",
            BeginGeldigheid = "2020-01-02",
            ArchiefActieTermijn = "P1Y",
            ProcesTermijn = "P2M",
            BesluitTypen = ["Besluit"],
            InformatieObjectTypen = ["Factuur"],
        };

        var result = Mapper.Map<ResultaatType>(request);
        var resultV13 = Mapper.Map<ResultaatType>(
            new V13Request.ResultaatTypeRequestDto
            {
                BeginGeldigheid = "2020-01-02",
                ArchiefActieTermijn = "P1Y",
                ProcesTermijn = "P2M",
                Omschrijving = "Toegekend",
            }
        );

        Assert.Equal(new DateOnly(2020, 1, 2), result.BeginGeldigheid);
        Assert.Equal(resultV13.ArchiefActieTermijn, result.ArchiefActieTermijn);
        Assert.NotNull(result.ArchiefActieTermijn);
        Assert.Equal(resultV13.ProcesTermijn, result.ProcesTermijn);
        Assert.NotNull(result.ProcesTermijn);
        Assert.Equal("Toegekend", result.Omschrijving);
        Assert.True(result.ResultaatTypeBesluitTypen == null || result.ResultaatTypeBesluitTypen.Count == 0);
        Assert.True(result.ResultaatTypeInformatieObjectTypen == null || result.ResultaatTypeInformatieObjectTypen.Count == 0);
    }
}
