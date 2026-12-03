using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OneGround.ZGW.Catalogi.DataModel;
using OneGround.ZGW.Catalogi.Web.BusinessRules;
using OneGround.ZGW.Catalogi.Web.Handlers.v1;
using OneGround.ZGW.Catalogi.Web.Services;
using OneGround.ZGW.Common.Caching;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.DataModel;
using OneGround.ZGW.Common.Handlers;
using OneGround.ZGW.Common.Web;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Common.Web.Services;
using OneGround.ZGW.Common.Web.Services.AuditTrail;
using OneGround.ZGW.Common.Web.Services.UriServices;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.HandlerTests;

public class UpdateBesluitTypeCommandHandlerTests
{
    private const string TestOwner = "111111111";
    private const string TestCatalogusUrl = "http://catalogi.local/api/v1/catalogussen/22222222-2222-2222-2222-222222222222";

    /// <summary>
    /// When the informatieobjecttypen of a besluittype are replaced, the cached informatieobjecttypen that were linked before are invalidated: the ones
    /// of the same catalogus, with the omschrijving of an old relation, that are valid today. Nothing else.
    /// </summary>
    [Fact]
    public async Task Handle_InvalidatesOnlyTheCachedInformatieObjectTypenOfThisCatalogusThatWereLinkedBefore()
    {
        var catalogusId = Guid.NewGuid();
        var besluitTypeId = Guid.NewGuid();
        var today = DateOnly.FromDateTime(DateTime.Now.Date);

        var dbContext = new UnitTestZtcDbContext(
            new DbContextOptionsBuilder<ZtcDbContext>().UseInMemoryDatabase(databaseName: $"ztc-{Guid.NewGuid()}").Options
        );

        var catalogus = new Catalogus
        {
            Id = catalogusId,
            Owner = TestOwner,
            Domein = "TST",
            Rsin = TestOwner,
            ContactpersoonBeheerNaam = "Test",
        };
        var otherCatalogus = new Catalogus
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            Domein = "OTH",
            Rsin = TestOwner,
            ContactpersoonBeheerNaam = "Test",
        };

        var besluitType = new BesluitType
        {
            Id = besluitTypeId,
            Owner = TestOwner,
            CatalogusId = catalogusId,
            Catalogus = catalogus,
            Omschrijving = "Besluit",
            BeginGeldigheid = new DateOnly(2020, 1, 1),
            Concept = true,
            BesluitTypeZaakTypen = [],
            BesluitTypeResultaatTypen = [],
            BesluitTypeInformatieObjectTypen =
            [
                new BesluitTypeInformatieObjectType
                {
                    Id = Guid.NewGuid(),
                    Owner = TestOwner,
                    BesluitTypeId = besluitTypeId,
                    InformatieObjectTypeOmschrijving = "Old",
                },
            ],
        };

        InformatieObjectType CreateInformatieObjectType(Catalogus c, string omschrijving, DateOnly begin, DateOnly? einde) =>
            new()
            {
                Id = Guid.NewGuid(),
                Owner = TestOwner,
                CatalogusId = c.Id,
                Catalogus = c,
                Omschrijving = omschrijving,
                InformatieObjectCategorie = "Categorie",
                BeginGeldigheid = begin,
                EindeGeldigheid = einde,
                Concept = false,
            };

        var linkedBefore = CreateInformatieObjectType(catalogus, "Old", new DateOnly(2020, 1, 1), null);
        dbContext.Catalogussen.AddRange(catalogus, otherCatalogus);
        dbContext.BesluitTypen.Add(besluitType);
        dbContext.InformatieObjectTypen.AddRange(
            linkedBefore,
            CreateInformatieObjectType(otherCatalogus, "Old", new DateOnly(2020, 1, 1), null), // same omschrijving, other catalogus: not touched
            CreateInformatieObjectType(catalogus, "Unrelated", new DateOnly(2020, 1, 1), null), // same catalogus, never linked: not touched
            CreateInformatieObjectType(catalogus, "Old", new DateOnly(2019, 1, 1), today.AddDays(-1)), // an earlier version that ended: not touched
            CreateInformatieObjectType(catalogus, "Old", today.AddDays(1), null) // a version that starts tomorrow: not touched
        );
        await dbContext.SaveChangesAsync();

        var uriServiceMock = new Mock<IEntityUriService>();
        uriServiceMock.Setup(m => m.GetId(TestCatalogusUrl)).Returns(catalogusId);

        var authorizationContextAccessorMock = new Mock<IAuthorizationContextAccessor>();
        authorizationContextAccessorMock
            .Setup(m => m.AuthorizationContext)
            .Returns(new AuthorizationContext(new AuthorizedApplication { HasAllAuthorizations = true, Rsin = TestOwner }, []));

        var conceptBusinessRuleMock = new Mock<IConceptBusinessRule>();
        conceptBusinessRuleMock.Setup(m => m.ValidateConcept(It.IsAny<IConceptEntity>(), It.IsAny<List<ValidationError>>())).Returns(true);
        conceptBusinessRuleMock
            .Setup(m => m.ValidateConceptRelation(It.IsAny<IConceptEntity>(), It.IsAny<List<ValidationError>>(), It.IsAny<decimal>()))
            .Returns(true);
        conceptBusinessRuleMock
            .Setup(m => m.ValidateGeldigheid(It.IsAny<List<IConceptEntity>>(), It.IsAny<IConceptEntity>(), It.IsAny<List<ValidationError>>()))
            .Returns(true);

        var besluitTypeDataServiceMock = new Mock<IBesluitTypeDataService>();
        besluitTypeDataServiceMock
            .Setup(m => m.GetAsync(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(besluitType);

        var auditTrailFactoryMock = new Mock<IAuditTrailFactory>();
        auditTrailFactoryMock.Setup(m => m.Create(It.IsAny<AuditTrailOptions>(), It.IsAny<bool>())).Returns(new Mock<IAuditTrailService>().Object);

        var cacheInvalidatorMock = new Mock<ICacheInvalidator>();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string> { { "Application:DontSendNotificaties", "true" } }!)
            .Build();

        var sut = new UpdateBesluitTypeCommandHandler(
            NullLogger<UpdateBesluitTypeCommandHandler>.Instance,
            configuration,
            dbContext,
            uriServiceMock.Object,
            conceptBusinessRuleMock.Object,
            Mock.Of<IEntityUpdater<BesluitType>>(),
            Mock.Of<INotificatieService>(),
            authorizationContextAccessorMock.Object,
            cacheInvalidatorMock.Object,
            Mock.Of<IBesluitTypeRelationsValidator>(),
            auditTrailFactoryMock.Object,
            besluitTypeDataServiceMock.Object
        );

        var command = new UpdateBesluitTypeCommand
        {
            Id = besluitTypeId,
            Catalogus = TestCatalogusUrl,
            IsPartialUpdate = true,
            InformatieObjectTypen = [], // the relation to 'Old' is removed
            BesluitType = new BesluitType
            {
                Omschrijving = "Besluit",
                BeginGeldigheid = new DateOnly(2020, 1, 1),
                Concept = true,
            },
        };

        var result = await sut.Handle(command, CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);
        cacheInvalidatorMock.Verify(
            c =>
                c.InvalidateAsync(
                    CacheEntity.InformatieObjectType,
                    It.Is<IList<Guid>>(ids => ids.Count == 1 && ids[0] == linkedBefore.Id),
                    TestOwner
                ),
            Times.Once
        );
    }
}
