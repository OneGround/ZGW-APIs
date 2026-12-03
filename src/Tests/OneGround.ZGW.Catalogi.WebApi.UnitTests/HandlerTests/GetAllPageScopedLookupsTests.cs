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
using OneGround.ZGW.Catalogi.Web.Handlers.v1;
using OneGround.ZGW.Catalogi.Web.Models.v1;
using OneGround.ZGW.Common.Handlers;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Common.Web.Models;
using OneGround.ZGW.Common.Web.Services.UriServices;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.HandlerTests;

/// <summary>
/// The lists resolve the soft relations (on omschrijving or identificatie) with a lookup that is restricted to the entities of the current page. These
/// tests pin that every entity of every page still gets its relations resolved when the entities are spread over several pages.
/// </summary>
public class GetAllPageScopedLookupsTests
{
    private const string TestOwner = "111111111";

    private static UnitTestZtcDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ZtcDbContext>().UseInMemoryDatabase(databaseName: $"ztc-{Guid.NewGuid()}").Options);

    private static Catalogus CreateCatalogus() =>
        new()
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            Domein = "TST",
            Rsin = TestOwner,
            ContactpersoonBeheerNaam = "Test",
        };

    private static ZaakType CreateZaakType(Catalogus catalogus, string identificatie) =>
        new()
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            Identificatie = identificatie,
            CatalogusId = catalogus.Id,
            Catalogus = catalogus,
            Concept = false,
            Doel = "Test",
            Aanleiding = "Test",
            HandelingInitiator = "Test",
            Onderwerp = "Test",
            HandelingBehandelaar = "Test",
        };

    private static BesluitType CreateBesluitType(Catalogus catalogus, string omschrijving) =>
        new()
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            CatalogusId = catalogus.Id,
            Catalogus = catalogus,
            Omschrijving = omschrijving,
            BeginGeldigheid = new DateOnly(2020, 1, 1),
            EindeGeldigheid = null,
            Concept = false,
        };

    private static Mock<IAuthorizationContextAccessor> Authorization()
    {
        var mock = new Mock<IAuthorizationContextAccessor>();
        mock.Setup(m => m.AuthorizationContext)
            .Returns(new AuthorizationContext(new AuthorizedApplication { HasAllAuthorizations = true, Rsin = TestOwner }, []));
        return mock;
    }

    private static IConfiguration Configuration() =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { { "Application:DontSendNotificaties", "true" } }!).Build();

    [Fact]
    public async Task GetAllZaakTypen_ResolvesTheRelationsOfEveryZaakTypeOnEveryPage()
    {
        var context = CreateContext();
        var catalogus = CreateCatalogus();
        context.Catalogussen.Add(catalogus);
        context.BesluitTypen.Add(CreateBesluitType(catalogus, "Besluit"));

        // Five zaaktypen, each with a soft relation to the besluittype and to the deelzaaktype 'DEEL' (itself a zaaktype in the same catalogus)
        var deel = CreateZaakType(catalogus, "DEEL");
        context.ZaakTypen.Add(deel);
        var zaakTypen = Enumerable.Range(1, 5).Select(i => CreateZaakType(catalogus, $"ZT{i}")).ToList();
        context.ZaakTypen.AddRange(zaakTypen);
        foreach (var zaakType in zaakTypen)
        {
            context.ZaakTypeBesluitTypen.Add(
                new ZaakTypeBesluitType
                {
                    Id = Guid.NewGuid(),
                    Owner = TestOwner,
                    ZaakTypeId = zaakType.Id,
                    BesluitTypeOmschrijving = "Besluit",
                }
            );
            context.ZaakTypeDeelZaakTypen.Add(
                new ZaakTypeDeelZaakType
                {
                    Id = Guid.NewGuid(),
                    Owner = TestOwner,
                    ZaakTypeId = zaakType.Id,
                    DeelZaakTypeIdentificatie = "DEEL",
                }
            );
        }
        await context.SaveChangesAsync();

        var sut = new GetAllZaakTypenQueryHandler(
            NullLogger<GetAllZaakTypenQueryHandler>.Instance,
            Configuration(),
            Mock.Of<IEntityUriService>(),
            context,
            Authorization().Object
        );

        var all = new List<ZaakType>();
        foreach (var page in new[] { 1, 2, 3 })
        {
            var result = await sut.Handle(
                new GetAllZaakTypenQuery
                {
                    GetAllZaakTypenFilter = new GetAllZaakTypenFilter { Status = ConceptStatus.alles, Trefwoorden = [] },
                    Pagination = new PaginationFilter { Page = page, Size = 2 },
                },
                CancellationToken.None
            );
            Assert.Equal(QueryStatus.OK, result.Status);
            all.AddRange(result.Result.PageResult);
        }

        // 'DEEL' itself is a zaaktype of the catalogus too: only the five that carry the relations are asserted
        var withRelations = all.Where(z => z.Identificatie.StartsWith("ZT")).ToList();
        Assert.Equal(5, withRelations.Count);
        Assert.All(
            withRelations,
            z =>
            {
                var besluitType = Assert.Single(z.ZaakTypeBesluitTypen);
                Assert.Equal("Besluit", besluitType.BesluitType?.Omschrijving);
                var deelZaakType = Assert.Single(z.ZaakTypeDeelZaakTypen);
                Assert.Equal("DEEL", deelZaakType.DeelZaakType?.Identificatie);
            }
        );
    }

    [Fact]
    public async Task GetAllBesluitTypen_ResolvesTheZaakTypenOfEveryBesluitTypeOnEveryPage()
    {
        var context = CreateContext();
        var catalogus = CreateCatalogus();
        context.Catalogussen.Add(catalogus);

        var zaakType = CreateZaakType(catalogus, "ZT");
        context.ZaakTypen.Add(zaakType);

        // Five besluittypen, all referenced (on omschrijving) by the same zaaktype
        var besluitTypen = Enumerable.Range(1, 5).Select(i => CreateBesluitType(catalogus, $"Besluit{i}")).ToList();
        context.BesluitTypen.AddRange(besluitTypen);
        foreach (var besluitType in besluitTypen)
        {
            context.ZaakTypeBesluitTypen.Add(
                new ZaakTypeBesluitType
                {
                    Id = Guid.NewGuid(),
                    Owner = TestOwner,
                    ZaakTypeId = zaakType.Id,
                    BesluitTypeOmschrijving = besluitType.Omschrijving,
                }
            );
        }
        await context.SaveChangesAsync();

        var sut = new GetAllBesluitTypenQueryHandler(
            NullLogger<GetAllBesluitTypenQueryHandler>.Instance,
            Configuration(),
            Mock.Of<IEntityUriService>(),
            context,
            Authorization().Object
        );

        var all = new List<BesluitType>();
        foreach (var page in new[] { 1, 2, 3 })
        {
            var result = await sut.Handle(
                new GetAllBesluitTypenQuery
                {
                    GetAllBesluitTypenFilter = new GetAllBesluitTypenFilter { Status = ConceptStatus.alles },
                    Pagination = new PaginationFilter { Page = page, Size = 2 },
                },
                CancellationToken.None
            );
            Assert.Equal(QueryStatus.OK, result.Status);
            all.AddRange(result.Result.PageResult);
        }

        Assert.Equal(5, all.Count);
        Assert.All(
            all,
            b =>
            {
                var relation = Assert.Single(b.BesluitTypeZaakTypen);
                Assert.Equal("ZT", relation.ZaakType?.Identificatie);
            }
        );
    }
}
