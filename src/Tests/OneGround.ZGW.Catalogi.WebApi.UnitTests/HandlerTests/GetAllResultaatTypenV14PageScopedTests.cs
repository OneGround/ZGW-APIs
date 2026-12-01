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
/// The v1.4 resultaattypen list resolves the soft relations with lookups that are restricted to the resultaattypen of the current page. Every
/// resultaattype on every page still has to get its relations resolved.
/// </summary>
public class GetAllResultaatTypenV14PageScopedTests
{
    private const string TestOwner = "111111111";

    [Fact]
    public async Task GetAll_ResolvesTheBesluitTypenAndInformatieObjectTypenOfEveryResultaatTypeOnEveryPage()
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
        var zaakType = new ZaakType
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            CatalogusId = catalogus.Id,
            Catalogus = catalogus,
            Concept = false,
            Doel = "Test",
            Aanleiding = "Test",
            HandelingInitiator = "Test",
            Onderwerp = "Test",
            HandelingBehandelaar = "Test",
        };
        context.Catalogussen.Add(catalogus);
        context.ZaakTypen.Add(zaakType);
        context.BesluitTypen.Add(
            new BesluitType
            {
                Id = Guid.NewGuid(),
                Owner = TestOwner,
                CatalogusId = catalogus.Id,
                Catalogus = catalogus,
                Omschrijving = "Besluit",
                BeginGeldigheid = new DateOnly(2020, 1, 1),
                Concept = false,
            }
        );
        context.InformatieObjectTypen.Add(
            new InformatieObjectType
            {
                Id = Guid.NewGuid(),
                Owner = TestOwner,
                CatalogusId = catalogus.Id,
                Catalogus = catalogus,
                Omschrijving = "Factuur",
                InformatieObjectCategorie = "Test",
                BeginGeldigheid = new DateOnly(2020, 1, 1),
                Concept = false,
            }
        );

        // Five resultaattypen, each with a soft relation to the besluittype and to the informatieobjecttype
        foreach (var i in Enumerable.Range(1, 5))
        {
            var resultaatType = new ResultaatType
            {
                Id = Guid.NewGuid(),
                Owner = TestOwner,
                ZaakTypeId = zaakType.Id,
                ZaakType = zaakType,
                Omschrijving = $"RT{i}",
                ResultaatTypeOmschrijving = "Test",
                OmschrijvingGeneriek = "Test",
                SelectieLijstKlasse = "http://referentielijsten.local/api/v1/resultaten/44444444-4444-4444-4444-444444444444",
            };
            context.ResultaatTypen.Add(resultaatType);
            context.ResultaatTypeBesluitTypen.Add(
                new ResultaatTypeBesluitType
                {
                    Id = Guid.NewGuid(),
                    Owner = TestOwner,
                    ResultaatTypeId = resultaatType.Id,
                    BesluitTypeOmschrijving = "Besluit",
                }
            );
            context.ResultaatTypeInformatieObjectTypen.Add(
                new ResultaatTypeInformatieObjectType
                {
                    Id = Guid.NewGuid(),
                    Owner = TestOwner,
                    ResultaatTypeId = resultaatType.Id,
                    InformatieObjectTypeOmschrijving = "Factuur",
                }
            );
        }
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

        var all = new List<ResultaatType>();
        foreach (var page in new[] { 1, 2, 3 })
        {
            var result = await sut.Handle(
                new GetAllResultaatTypenQuery
                {
                    GetAllResultaatTypenFilter = new Catalogi.Web.Models.v1._3.GetAllResultaatTypenFilter { Status = ConceptStatus.alles },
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
            r =>
            {
                Assert.Equal("Besluit", Assert.Single(r.ResultaatTypeBesluitTypen).BesluitType?.Omschrijving);
                Assert.Equal("Factuur", Assert.Single(r.ResultaatTypeInformatieObjectTypen).InformatieObjectType?.Omschrijving);
            }
        );
    }
}
