using System;
using MapsterMapper;
using OneGround.ZGW.Common.DataModel;
using OneGround.ZGW.Documenten.Contracts.v1;
using OneGround.ZGW.Documenten.Contracts.v1._7.Requests;
using OneGround.ZGW.Documenten.DataModel;
using Xunit;

namespace OneGround.ZGW.Documenten.WebApi.UnitTests.MappingTests.v1_7;

/// <summary>
/// The string-to-enum conversions of the create request (vertrouwelijkheidaanduiding, status, soort, algoritme):
/// null/empty, a valid name and an unrecognized name.
/// </summary>
public class RequestToDomainEnumConversionTests : IDisposable
{
    private readonly DrcMapperTestHost _host = new DrcMapperTestHost();
    private readonly IMapper _mapper;

    public RequestToDomainEnumConversionTests()
    {
        _mapper = _host.Mapper;
    }

    public void Dispose() => _host.Dispose();

    private static EnkelvoudigInformatieObjectCreateRequestDto CreateRequestDto()
    {
        return new EnkelvoudigInformatieObjectCreateRequestDto
        {
            Identificatie = "DOC-2020-0000001",
            Bronorganisatie = "999990561",
            CreatieDatum = "2020-11-12",
            Titel = "My document",
            Auteur = "somebody",
            Formaat = "",
            Taal = "eng",
            Bestandsnaam = "document.pdf",
            Bestandsomvang = 12345,
            Inhoud = "TWFuIGlzIGRpc3Rpbmd1aXNoZWQsIG5vdCBvbmx5IGJ5IGhpcyByZWFzb24sIGJ1dCAuLi4=",
            Link = "(no link)",
            Beschrijving = "My description of the document",
            OntvangstDatum = "2020-11-13",
            VerzendDatum = "2020-11-14",
            IndicatieGebruiksrecht = true,
            Ondertekening = new OndertekeningDto { Soort = Soort.digitaal.ToString(), Datum = "2020-11-18" },
            Integriteit = new IntegriteitDto
            {
                Algoritme = Algoritme.crc_32.ToString(),
                Waarde = "123",
                Datum = "2020-11-17",
            },
            InformatieObjectType = "https://some-informatieobjecttype",
            Vertrouwelijkheidaanduiding = VertrouwelijkheidAanduiding.openbaar.ToString(),
            Status = Status.definitief.ToString(),
        };
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void VertrouwelijkheidAanduidingFromString_Null_Or_Empty_Maps_To_Null(string input)
    {
        // Setup
        var value = CreateRequestDto();
        value.Vertrouwelijkheidaanduiding = input;

        // Act
        var result = _mapper.Map<EnkelvoudigInformatieObjectVersie>(value);

        // Assert
        Assert.Null(result.Vertrouwelijkheidaanduiding);
    }

    [Fact]
    public void VertrouwelijkheidAanduidingFromString_Valid_Name_Maps_To_Enum()
    {
        // Setup
        var value = CreateRequestDto();
        value.Vertrouwelijkheidaanduiding = VertrouwelijkheidAanduiding.geheim.ToString();

        // Act
        var result = _mapper.Map<EnkelvoudigInformatieObjectVersie>(value);

        // Assert
        Assert.Equal(VertrouwelijkheidAanduiding.geheim, result.Vertrouwelijkheidaanduiding);
    }

    [Fact]
    public void VertrouwelijkheidAanduidingFromString_Unrecognized_Name_Throws()
    {
        // Setup
        var value = CreateRequestDto();
        value.Vertrouwelijkheidaanduiding = "not-a-real-value";

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => _mapper.Map<EnkelvoudigInformatieObjectVersie>(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void StatusFromString_Null_Or_Empty_Maps_To_Null(string input)
    {
        // Setup
        var value = CreateRequestDto();
        value.Status = input;

        // Act
        var result = _mapper.Map<EnkelvoudigInformatieObjectVersie>(value);

        // Assert
        Assert.Null(result.Status);
    }

    [Fact]
    public void StatusFromString_Valid_Name_Maps_To_Enum()
    {
        // Setup
        var value = CreateRequestDto();
        value.Status = Status.gearchiveerd.ToString();

        // Act
        var result = _mapper.Map<EnkelvoudigInformatieObjectVersie>(value);

        // Assert
        Assert.Equal(Status.gearchiveerd, result.Status);
    }

    [Fact]
    public void StatusFromString_Unrecognized_Name_Throws()
    {
        // Setup
        var value = CreateRequestDto();
        value.Status = "not-a-real-value";

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => _mapper.Map<EnkelvoudigInformatieObjectVersie>(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void SoortFromString_Null_Or_Empty_Maps_To_Null(string input)
    {
        // Setup
        var value = CreateRequestDto();
        value.Ondertekening.Soort = input;

        // Act
        var result = _mapper.Map<EnkelvoudigInformatieObjectVersie>(value);

        // Assert
        Assert.Null(result.Ondertekening_Soort);
    }

    [Fact]
    public void SoortFromString_Valid_Name_Maps_To_Enum()
    {
        // Setup
        var value = CreateRequestDto();
        value.Ondertekening.Soort = Soort.pki.ToString();

        // Act
        var result = _mapper.Map<EnkelvoudigInformatieObjectVersie>(value);

        // Assert
        Assert.Equal(Soort.pki, result.Ondertekening_Soort);
    }

    [Fact]
    public void SoortFromString_Unrecognized_Name_Throws()
    {
        // Setup
        var value = CreateRequestDto();
        value.Ondertekening.Soort = "not-a-real-value";

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => _mapper.Map<EnkelvoudigInformatieObjectVersie>(value));
    }

    [Fact]
    public void AlgoritmeFromString_Valid_Name_Maps_To_Enum()
    {
        // Setup
        var value = CreateRequestDto();
        value.Integriteit.Algoritme = Algoritme.sha_256.ToString();

        // Act
        var result = _mapper.Map<EnkelvoudigInformatieObjectVersie>(value);

        // Assert
        Assert.Equal(Algoritme.sha_256, result.Integriteit_Algoritme);
    }

    [Fact]
    public void AlgoritmeFromString_Null_Throws_ArgumentNullException()
    {
        // Setup: unlike the other three helpers, AlgoritmeFromString has no nullable return - a null
        // input throws ArgumentNullException rather than mapping to null.
        var value = CreateRequestDto();
        value.Integriteit.Algoritme = null;

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => _mapper.Map<EnkelvoudigInformatieObjectVersie>(value));
    }

    [Fact]
    public void AlgoritmeFromString_Unrecognized_Name_Throws_InvalidOperationException()
    {
        // Setup
        var value = CreateRequestDto();
        value.Integriteit.Algoritme = "not-a-real-value";

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => _mapper.Map<EnkelvoudigInformatieObjectVersie>(value));
    }
}
