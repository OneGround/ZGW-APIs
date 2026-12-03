using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OneGround.ZGW.Catalogi.DataModel;
using OneGround.ZGW.Catalogi.Web.Handlers.v1._4;
using OneGround.ZGW.Common.Handlers;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Common.Web.Models;
using OneGround.ZGW.Common.Web.Services.UriServices;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.HandlerTests;

/// <summary>
/// The filters on the status and on the datumGeldigheid of the v1.4 resultaattypen list. The datumGeldigheid and the status are those of the zaaktype
/// (for the status) and of the resultaattype itself (for the datumGeldigheid).
/// </summary>
public class GetAllResultaatTypenV14FilterTests
{
    private const string TestOwner = "111111111";

    private static async Task<List<string>> GetAllAsync(
        Action<ZtcDbContext, ZaakType> seed,
        Catalogi.Web.Models.v1._3.GetAllResultaatTypenFilter filter
    )
    {
        var context = new UnitTestZtcDbContext(
            new DbContextOptionsBuilder<ZtcDbContext>().UseInMemoryDatabase(databaseName: $"ztc-{Guid.NewGuid()}").Options
        );
        var catalogus = new Catalogus
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            Domein = "TST",
            Rsin = TestOwner,
            ContactpersoonBeheerNaam = "Test",
        };
        context.Catalogussen.Add(catalogus);
        seed(context, new ZaakType { CatalogusId = catalogus.Id, Catalogus = catalogus });
        await context.SaveChangesAsync();

        var authorization = new Mock<IAuthorizationContextAccessor>();
        authorization
            .Setup(m => m.AuthorizationContext)
            .Returns(new AuthorizationContext(new AuthorizedApplication { HasAllAuthorizations = true, Rsin = TestOwner }, []));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string> { { "Application:DontSendNotificaties", "true" } }!)
            .Build();

        var sut = new GetAllResultaatTypenQueryHandler(
            NullLogger<GetAllResultaatTypenQueryHandler>.Instance,
            configuration,
            Mock.Of<IEntityUriService>(),
            context,
            authorization.Object
        );

        var result = await sut.Handle(
            new GetAllResultaatTypenQuery
            {
                GetAllResultaatTypenFilter = filter,
                Pagination = new PaginationFilter { Page = 1, Size = 25 },
            },
            CancellationToken.None
        );

        Assert.Equal(QueryStatus.OK, result.Status);
        return result.Result.PageResult.Select(r => r.Omschrijving).OrderBy(o => o).ToList();
    }

    private static ZaakType NewZaakType(ZaakType template, bool concept) =>
        new()
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            CatalogusId = template.CatalogusId,
            Catalogus = template.Catalogus,
            Concept = concept,
            Doel = "Test",
            Aanleiding = "Test",
            HandelingInitiator = "Test",
            Onderwerp = "Test",
            HandelingBehandelaar = "Test",
        };

    private static ResultaatType NewResultaatType(ZaakType zaakType, string omschrijving, DateOnly begin, DateOnly? einde) =>
        new()
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            ZaakTypeId = zaakType.Id,
            ZaakType = zaakType,
            Omschrijving = omschrijving,
            ResultaatTypeOmschrijving = "Test",
            OmschrijvingGeneriek = "Test",
            SelectieLijstKlasse = "http://referentielijsten.local/api/v1/resultaten/44444444-4444-4444-4444-444444444444",
            BeginGeldigheid = begin,
            EindeGeldigheid = einde,
        };

    private static void SeedGeldigheid(ZtcDbContext context, ZaakType template)
    {
        var zaakType = NewZaakType(template, concept: false);
        context.ZaakTypen.Add(zaakType);
        context.ResultaatTypen.AddRange(
            NewResultaatType(zaakType, "open", new DateOnly(2020, 1, 1), null),
            NewResultaatType(zaakType, "closed", new DateOnly(2020, 1, 1), new DateOnly(2021, 12, 31)),
            NewResultaatType(zaakType, "future", new DateOnly(2030, 1, 1), null)
        );
    }

    [Theory]
    [InlineData("2021-06-01", new[] { "closed", "open" })]
    [InlineData("2021-12-31", new[] { "closed", "open" })]
    [InlineData("2022-01-01", new[] { "open" })]
    [InlineData("2031-01-01", new[] { "future", "open" })]
    [InlineData("2019-01-01", new string[0])]
    public async Task DatumGeldigheid_GivesTheResultaatTypenThatAreValidOnThatDate(string datum, string[] expected)
    {
        var result = await GetAllAsync(
            SeedGeldigheid,
            new Catalogi.Web.Models.v1._3.GetAllResultaatTypenFilter { Status = ConceptStatus.alles, DatumGeldigheid = DateOnly.Parse(datum) }
        );

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task WithoutDatumGeldigheid_AllResultaatTypenAreGiven()
    {
        var result = await GetAllAsync(SeedGeldigheid, new Catalogi.Web.Models.v1._3.GetAllResultaatTypenFilter { Status = ConceptStatus.alles });

        Assert.Equal(["closed", "future", "open"], result);
    }

    [Theory]
    [InlineData(ConceptStatus.concept, new[] { "of-concept" })]
    [InlineData(ConceptStatus.definitief, new[] { "of-definitief" })]
    [InlineData(ConceptStatus.alles, new[] { "of-concept", "of-definitief" })]
    public async Task Status_FiltersOnTheConceptStatusOfTheZaakType(ConceptStatus status, string[] expected)
    {
        var result = await GetAllAsync(
            (context, template) =>
            {
                var concept = NewZaakType(template, concept: true);
                var definitief = NewZaakType(template, concept: false);
                context.ZaakTypen.AddRange(concept, definitief);
                context.ResultaatTypen.AddRange(
                    NewResultaatType(concept, "of-concept", new DateOnly(2020, 1, 1), null),
                    NewResultaatType(definitief, "of-definitief", new DateOnly(2020, 1, 1), null)
                );
            },
            new Catalogi.Web.Models.v1._3.GetAllResultaatTypenFilter { Status = status }
        );

        Assert.Equal(expected, result);
    }
}
