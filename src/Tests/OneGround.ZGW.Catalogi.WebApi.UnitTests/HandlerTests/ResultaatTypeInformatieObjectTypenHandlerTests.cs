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
using OneGround.ZGW.Catalogi.Web.BusinessRules;
using OneGround.ZGW.Catalogi.Web.Handlers.v1._4;
using OneGround.ZGW.Common.Caching;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Handlers;
using OneGround.ZGW.Common.ServiceAgent;
using OneGround.ZGW.Common.Web;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Common.Web.Models;
using OneGround.ZGW.Common.Web.Services.AuditTrail;
using OneGround.ZGW.Common.Web.Services.UriServices;
using OneGround.ZGW.Referentielijsten.Contracts.v1;
using OneGround.ZGW.Referentielijsten.Contracts.v1.Responses;
using OneGround.ZGW.Referentielijsten.ServiceAgent;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.HandlerTests;

/// <summary>
/// The v1.4 resultaattype handlers keep the informatieobjecttypen as omschrijvingen: a relation to an informatieobjecttype that does not exist (yet)
/// within the catalogus is stored and returned as a soft reference, and it is resolved as soon as a matching informatieobjecttype exists.
/// </summary>
public class ResultaatTypeInformatieObjectTypenHandlerTests
{
    private const string TestOwner = "111111111";
    private const string TestZaakTypeUrl = "http://catalogi.local/api/v1/zaaktypen/33333333-3333-3333-3333-333333333333";
    private const string SelectieLijstKlasse = "http://referentielijsten.local/api/v1/resultaten/44444444-4444-4444-4444-444444444444";

    private sealed class Seed
    {
        public UnitTestZtcDbContext Context { get; } =
            new(new DbContextOptionsBuilder<ZtcDbContext>().UseInMemoryDatabase(databaseName: $"ztc-{Guid.NewGuid()}").Options);

        public Guid CatalogusId { get; } = Guid.NewGuid();
        public Guid ZaakTypeId { get; } = Guid.NewGuid();
        public Guid ResultaatTypeId { get; } = Guid.NewGuid();
        public Catalogus Catalogus { get; private set; }

        public static async Task<Seed> CreateAsync(params string[] storedOmschrijvingen)
        {
            var seed = new Seed();
            seed.Catalogus = new Catalogus
            {
                Id = seed.CatalogusId,
                Owner = TestOwner,
                Domein = "TST",
                Rsin = TestOwner,
                ContactpersoonBeheerNaam = "Test",
            };
            var zaakType = new ZaakType
            {
                Id = seed.ZaakTypeId,
                Owner = TestOwner,
                CatalogusId = seed.CatalogusId,
                Catalogus = seed.Catalogus,
                Doel = "Test",
                Aanleiding = "Test",
                HandelingInitiator = "Test",
                Onderwerp = "Test",
                HandelingBehandelaar = "Test",
            };
            var resultaatType = new ResultaatType
            {
                Id = seed.ResultaatTypeId,
                Owner = TestOwner,
                ZaakTypeId = seed.ZaakTypeId,
                ZaakType = zaakType,
                Omschrijving = "Test",
                ResultaatTypeOmschrijving = "Test",
                OmschrijvingGeneriek = "Test",
                SelectieLijstKlasse = SelectieLijstKlasse,
            };

            seed.Context.Catalogussen.Add(seed.Catalogus);
            seed.Context.ZaakTypen.Add(zaakType);
            seed.Context.ResultaatTypen.Add(resultaatType);
            foreach (var omschrijving in storedOmschrijvingen)
            {
                seed.Context.ResultaatTypeInformatieObjectTypen.Add(
                    new ResultaatTypeInformatieObjectType
                    {
                        Id = Guid.NewGuid(),
                        Owner = TestOwner,
                        ResultaatTypeId = seed.ResultaatTypeId,
                        InformatieObjectTypeOmschrijving = omschrijving,
                    }
                );
            }
            await seed.Context.SaveChangesAsync();
            return seed;
        }

        public async Task AddInformatieObjectTypeAsync(string omschrijving, bool concept = false)
        {
            Context.InformatieObjectTypen.Add(
                new InformatieObjectType
                {
                    Id = Guid.NewGuid(),
                    Owner = TestOwner,
                    CatalogusId = CatalogusId,
                    Catalogus = Catalogus,
                    Omschrijving = omschrijving,
                    InformatieObjectCategorie = "Test",
                    BeginGeldigheid = new DateOnly(2020, 1, 1),
                    EindeGeldigheid = null,
                    Concept = concept,
                }
            );
            await Context.SaveChangesAsync();
        }
    }

    private static Mock<IAuthorizationContextAccessor> Authorization()
    {
        var mock = new Mock<IAuthorizationContextAccessor>();
        mock.Setup(m => m.AuthorizationContext)
            .Returns(new AuthorizationContext(new AuthorizedApplication { HasAllAuthorizations = true, Rsin = TestOwner }, []));
        return mock;
    }

    private static IConfiguration Configuration() =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { { "Application:DontSendNotificaties", "true" } }!).Build();

    private static async Task<ResultaatType> GetAsync(Seed seed)
    {
        var sut = new GetResultaatTypeQueryHandler(
            NullLogger<GetResultaatTypeQueryHandler>.Instance,
            Configuration(),
            Mock.Of<IEntityUriService>(),
            seed.Context,
            Authorization().Object
        );

        var result = await sut.Handle(new GetResultaatTypeQuery { Id = seed.ResultaatTypeId }, CancellationToken.None);

        Assert.Equal(QueryStatus.OK, result.Status);
        return result.Result;
    }

    private static async Task<ResultaatType> GetAllAsync(Seed seed)
    {
        var sut = new GetAllResultaatTypenQueryHandler(
            NullLogger<GetAllResultaatTypenQueryHandler>.Instance,
            Configuration(),
            Mock.Of<IEntityUriService>(),
            seed.Context,
            Authorization().Object
        );

        var result = await sut.Handle(
            new GetAllResultaatTypenQuery
            {
                GetAllResultaatTypenFilter = new Catalogi.Web.Models.v1._3.GetAllResultaatTypenFilter { Status = ConceptStatus.alles },
                Pagination = new PaginationFilter { Page = 1, Size = 10 },
            },
            CancellationToken.None
        );

        Assert.Equal(QueryStatus.OK, result.Status);
        return Assert.Single(result.Result.PageResult);
    }

    [Fact]
    public async Task Get_InformatieObjectTypeNotFound_KeepsTheSoftReference()
    {
        var seed = await Seed.CreateAsync("Onbekend");

        var result = await GetAsync(seed);

        var relation = Assert.Single(result.ResultaatTypeInformatieObjectTypen);
        Assert.Equal("Onbekend", relation.InformatieObjectTypeOmschrijving);
        Assert.Null(relation.InformatieObjectType);
    }

    [Fact]
    public async Task Get_InformatieObjectTypeExists_ResolvesTheNavigationAndKeepsTheOthersSoft()
    {
        var seed = await Seed.CreateAsync("Factuur", "Onbekend");
        await seed.AddInformatieObjectTypeAsync("Factuur");

        var result = await GetAsync(seed);

        Assert.Equal(2, result.ResultaatTypeInformatieObjectTypen.Count);
        var resolved = Assert.Single(result.ResultaatTypeInformatieObjectTypen, r => r.InformatieObjectType != null);
        Assert.Equal("Factuur", resolved.InformatieObjectType.Omschrijving);
        var soft = Assert.Single(result.ResultaatTypeInformatieObjectTypen, r => r.InformatieObjectType == null);
        Assert.Equal("Onbekend", soft.InformatieObjectTypeOmschrijving);
    }

    [Fact]
    public async Task Get_InformatieObjectTypeIsConcept_StaysASoftReference()
    {
        var seed = await Seed.CreateAsync("Factuur");
        await seed.AddInformatieObjectTypeAsync("Factuur", concept: true);

        var result = await GetAsync(seed);

        var relation = Assert.Single(result.ResultaatTypeInformatieObjectTypen);
        Assert.Equal("Factuur", relation.InformatieObjectTypeOmschrijving);
        Assert.Null(relation.InformatieObjectType);
    }

    [Fact]
    public async Task Get_NoInformatieObjectTypen_GivesAnEmptyList()
    {
        var seed = await Seed.CreateAsync();

        var result = await GetAsync(seed);

        Assert.Empty(result.ResultaatTypeInformatieObjectTypen);
    }

    [Fact]
    public async Task GetAll_InformatieObjectTypeNotFound_KeepsTheSoftReference()
    {
        var seed = await Seed.CreateAsync("Onbekend");

        var result = await GetAllAsync(seed);

        var relation = Assert.Single(result.ResultaatTypeInformatieObjectTypen);
        Assert.Equal("Onbekend", relation.InformatieObjectTypeOmschrijving);
        Assert.Null(relation.InformatieObjectType);
    }

    [Fact]
    public async Task GetAll_InformatieObjectTypeExists_ResolvesTheNavigationAndKeepsTheOthersSoft()
    {
        var seed = await Seed.CreateAsync("Factuur", "Onbekend");
        await seed.AddInformatieObjectTypeAsync("Factuur");

        var result = await GetAllAsync(seed);

        Assert.Equal(2, result.ResultaatTypeInformatieObjectTypen.Count);
        var resolved = Assert.Single(result.ResultaatTypeInformatieObjectTypen, r => r.InformatieObjectType != null);
        Assert.Equal("Factuur", resolved.InformatieObjectType.Omschrijving);
        Assert.Equal("Factuur", resolved.InformatieObjectTypeOmschrijving);
        var soft = Assert.Single(result.ResultaatTypeInformatieObjectTypen, r => r.InformatieObjectType == null);
        Assert.Equal("Onbekend", soft.InformatieObjectTypeOmschrijving);
    }

    private static (Mock<IReferentielijstenServiceAgent> Agent, Mock<IAuditTrailFactory> AuditTrail, Mock<IConceptBusinessRule> Concept) Mocks()
    {
        var concept = new Mock<IConceptBusinessRule>();
        concept.Setup(m => m.ValidateConceptZaakType(It.IsAny<ZaakType>(), It.IsAny<List<ValidationError>>())).Returns(true);

        var agent = new Mock<IReferentielijstenServiceAgent>();
        agent
            .Setup(m => m.GetResultaatByUrl(It.IsAny<string>()))
            .ReturnsAsync(
                new ServiceAgentResponse<ResultaatResponseDto>(new ResultaatResponseDto { Waardering = Waardering.leeg, BewaarTermijn = null })
            );
        agent
            .Setup(m => m.GetResultaatTypeOmschrijvingByUrlAsync(It.IsAny<string>()))
            .ReturnsAsync(
                new ServiceAgentResponse<ResultaatTypeOmschrijvingResponseDto>(new ResultaatTypeOmschrijvingResponseDto { Omschrijving = "Test" })
            );

        var auditTrail = new Mock<IAuditTrailFactory>();
        auditTrail.Setup(m => m.Create(It.IsAny<AuditTrailOptions>(), It.IsAny<bool>())).Returns(new Mock<IAuditTrailService>().Object);

        return (agent, auditTrail, concept);
    }

    [Theory]
    [InlineData("Onbekend", false)]
    [InlineData("Factuur", true)]
    public async Task Create_StoresTheOmschrijvingAndResolvesWhenTheInformatieObjectTypeExists(string omschrijving, bool exists)
    {
        var seed = await Seed.CreateAsync();
        if (exists)
        {
            await seed.AddInformatieObjectTypeAsync("Factuur");
        }
        var (agent, auditTrail, concept) = Mocks();
        var uriService = new Mock<IEntityUriService>();
        uriService.Setup(m => m.GetId(TestZaakTypeUrl)).Returns(seed.ZaakTypeId);

        var sut = new CreateResultaatTypeCommandHandler(
            NullLogger<CreateResultaatTypeCommandHandler>.Instance,
            Configuration(),
            seed.Context,
            uriService.Object,
            concept.Object,
            Mock.Of<IResultaatTypeBusinessRuleService>(),
            agent.Object,
            Authorization().Object,
            Mock.Of<ICacheInvalidator>(),
            auditTrail.Object
        );
        var command = new CreateResultaatTypeCommand
        {
            ZaakType = TestZaakTypeUrl,
            BesluitTypen = [],
            InformatieObjectTypen = [omschrijving],
            ResultaatType = new ResultaatType
            {
                Omschrijving = "Test",
                ResultaatTypeOmschrijving = "Test",
                OmschrijvingGeneriek = "Test",
                SelectieLijstKlasse = SelectieLijstKlasse,
            },
        };

        var result = await sut.Handle(command, CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);
        var relation = Assert.Single(
            await seed.Context.ResultaatTypeInformatieObjectTypen.Where(r => r.ResultaatTypeId == command.ResultaatType.Id).ToListAsync()
        );
        Assert.Equal(omschrijving, relation.InformatieObjectTypeOmschrijving);
    }

    [Fact]
    public async Task Create_WithoutInformatieObjectTypen_StoresNone()
    {
        var seed = await Seed.CreateAsync();
        var (agent, auditTrail, concept) = Mocks();
        var uriService = new Mock<IEntityUriService>();
        uriService.Setup(m => m.GetId(TestZaakTypeUrl)).Returns(seed.ZaakTypeId);

        var sut = new CreateResultaatTypeCommandHandler(
            NullLogger<CreateResultaatTypeCommandHandler>.Instance,
            Configuration(),
            seed.Context,
            uriService.Object,
            concept.Object,
            Mock.Of<IResultaatTypeBusinessRuleService>(),
            agent.Object,
            Authorization().Object,
            Mock.Of<ICacheInvalidator>(),
            auditTrail.Object
        );

        var result = await sut.Handle(
            new CreateResultaatTypeCommand
            {
                ZaakType = TestZaakTypeUrl,
                BesluitTypen = null, // both collections are optional in the request
                InformatieObjectTypen = null,
                ResultaatType = new ResultaatType
                {
                    Omschrijving = "Test",
                    ResultaatTypeOmschrijving = "Test",
                    OmschrijvingGeneriek = "Test",
                    SelectieLijstKlasse = SelectieLijstKlasse,
                },
            },
            CancellationToken.None
        );

        Assert.Equal(CommandStatus.OK, result.Status);
        Assert.Empty(await seed.Context.ResultaatTypeInformatieObjectTypen.ToListAsync());
    }

    private static UpdateResultaatTypeCommandHandler CreateUpdateHandler(Seed seed, ICacheInvalidator cacheInvalidator = null)
    {
        var (agent, auditTrail, concept) = Mocks();
        var uriService = new Mock<IEntityUriService>();
        uriService.Setup(m => m.GetId(TestZaakTypeUrl)).Returns(seed.ZaakTypeId);

        return new UpdateResultaatTypeCommandHandler(
            NullLogger<UpdateResultaatTypeCommandHandler>.Instance,
            Configuration(),
            seed.Context,
            uriService.Object,
            concept.Object,
            Mock.Of<IResultaatTypeBusinessRuleService>(),
            Mock.Of<IEntityUpdater<ResultaatType>>(),
            agent.Object,
            Authorization().Object,
            cacheInvalidator ?? Mock.Of<ICacheInvalidator>(),
            auditTrail.Object
        );
    }

    private static UpdateResultaatTypeCommand CreateUpdateCommand(Seed seed, IEnumerable<string> informatieObjectTypen) =>
        new()
        {
            Id = seed.ResultaatTypeId,
            ZaakType = TestZaakTypeUrl,
            IsPartialUpdate = true,
            BesluitTypen = null, // optional in the request
            InformatieObjectTypen = informatieObjectTypen,
            ResultaatType = new ResultaatType { SelectieLijstKlasse = SelectieLijstKlasse },
        };

    [Fact]
    public async Task Update_ReplacesTheStoredInformatieObjectTypen()
    {
        var seed = await Seed.CreateAsync("Oud", "Blijft");
        await seed.AddInformatieObjectTypeAsync("Nieuw");

        var result = await CreateUpdateHandler(seed).Handle(CreateUpdateCommand(seed, ["Blijft", "Nieuw", "Onbekend"]), CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);
        var stored = await seed.Context.ResultaatTypeInformatieObjectTypen.Where(r => r.ResultaatTypeId == seed.ResultaatTypeId).ToListAsync();
        Assert.Equal(["Blijft", "Nieuw", "Onbekend"], stored.Select(r => r.InformatieObjectTypeOmschrijving).OrderBy(o => o));
    }

    [Fact]
    public async Task Update_WithoutInformatieObjectTypen_RemovesTheStoredOnes()
    {
        var seed = await Seed.CreateAsync("Oud");

        var result = await CreateUpdateHandler(seed).Handle(CreateUpdateCommand(seed, null), CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);
        Assert.Empty(await seed.Context.ResultaatTypeInformatieObjectTypen.Where(r => r.ResultaatTypeId == seed.ResultaatTypeId).ToListAsync());
    }

    [Fact]
    public async Task Update_InvalidatesOnlyTheCachedInformatieObjectTypenOfThisCatalogus()
    {
        var seed = await Seed.CreateAsync("Factuur");
        await seed.AddInformatieObjectTypeAsync("Factuur");
        var ownId = (await seed.Context.InformatieObjectTypen.SingleAsync()).Id;

        // The same omschrijving in another catalogus must not be touched
        var otherCatalogus = new Catalogus
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            Domein = "OTH",
            Rsin = TestOwner,
            ContactpersoonBeheerNaam = "Test",
        };
        seed.Context.Catalogussen.Add(otherCatalogus);
        seed.Context.InformatieObjectTypen.Add(
            new InformatieObjectType
            {
                Id = Guid.NewGuid(),
                Owner = TestOwner,
                CatalogusId = otherCatalogus.Id,
                Catalogus = otherCatalogus,
                Omschrijving = "Factuur",
                InformatieObjectCategorie = "Test",
                BeginGeldigheid = new DateOnly(2020, 1, 1),
            }
        );
        await seed.Context.SaveChangesAsync();

        var cacheInvalidator = new Mock<ICacheInvalidator>();
        var result = await CreateUpdateHandler(seed, cacheInvalidator.Object).Handle(CreateUpdateCommand(seed, []), CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);
        cacheInvalidator.Verify(
            c => c.InvalidateAsync(CacheEntity.InformatieObjectType, It.Is<IList<Guid>>(ids => ids.Count == 1 && ids[0] == ownId), TestOwner),
            Times.Once
        );
    }
}
