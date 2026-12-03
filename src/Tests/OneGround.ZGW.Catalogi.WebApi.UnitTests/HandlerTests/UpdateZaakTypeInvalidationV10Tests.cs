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
using OneGround.ZGW.Referentielijsten.ServiceAgent;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.HandlerTests;

/// <summary>
/// When a relation of a zaaktype is removed by an update, the cached types that were linked before are invalidated: the ones of the same catalogus,
/// with the omschrijving / identificatie of an old relation, that are valid today. Nothing else.
/// </summary>
public class UpdateZaakTypeInvalidationV10Tests
{
    private const string TestOwner = "111111111";
    private const string TestCatalogusUrl = "http://catalogi.local/api/v1/catalogussen/22222222-2222-2222-2222-222222222222";

    private enum Relation
    {
        BesluitTypen,
        DeelZaakTypen,
        GerelateerdeZaakTypen,
    }

    private static Catalogus CreateCatalogus(Guid id, string domein) =>
        new()
        {
            Id = id,
            Owner = TestOwner,
            Domein = domein,
            Rsin = TestOwner,
            ContactpersoonBeheerNaam = "Test",
        };

    private static ZaakType CreateZaakType(Catalogus catalogus, string identificatie, DateOnly begin, DateOnly? einde) =>
        new()
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            CatalogusId = catalogus.Id,
            Catalogus = catalogus,
            Identificatie = identificatie,
            BeginGeldigheid = begin,
            EindeGeldigheid = einde,
            Doel = "Test",
            Aanleiding = "Test",
            HandelingInitiator = "Test",
            Onderwerp = "Test",
            HandelingBehandelaar = "Test",
            Concept = false,
        };

    private static BesluitType CreateBesluitType(Catalogus catalogus, string omschrijving, DateOnly begin, DateOnly? einde) =>
        new()
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            CatalogusId = catalogus.Id,
            Catalogus = catalogus,
            Omschrijving = omschrijving,
            BeginGeldigheid = begin,
            EindeGeldigheid = einde,
            Concept = false,
        };

    /// <summary>
    /// Removes the relation 'Old' of a zaaktype and gives the ids of the cached types that are invalidated for it, next to the id of the only type that
    /// had to be invalidated (the one of this catalogus, with the omschrijving 'Old', that is valid today).
    /// </summary>
    private static async Task<(CommandStatus Status, Mock<ICacheInvalidator> Cache, Guid ExpectedId)> RemoveTheRelationAsync(Relation relation)
    {
        var catalogusId = Guid.NewGuid();
        var zaakTypeId = Guid.NewGuid();
        var today = DateOnly.FromDateTime(DateTime.Now.Date);

        var dbContext = new UnitTestZtcDbContext(
            new DbContextOptionsBuilder<ZtcDbContext>().UseInMemoryDatabase(databaseName: $"ztc-{Guid.NewGuid()}").Options
        );

        var catalogus = CreateCatalogus(catalogusId, "TST");
        var otherCatalogus = CreateCatalogus(Guid.NewGuid(), "OTH");

        var zaakType = CreateZaakType(catalogus, "ZT", new DateOnly(2020, 1, 1), null);
        zaakType.Id = zaakTypeId;
        zaakType.Concept = true;
        zaakType.ZaakTypeBesluitTypen = [];
        zaakType.ZaakTypeInformatieObjectTypen = [];
        zaakType.ZaakTypeDeelZaakTypen = [];
        zaakType.ZaakTypeGerelateerdeZaakTypen = [];

        dbContext.Catalogussen.AddRange(catalogus, otherCatalogus);
        dbContext.ZaakTypen.Add(zaakType);

        Guid expectedId;
        switch (relation)
        {
            case Relation.BesluitTypen:
                zaakType.ZaakTypeBesluitTypen =
                [
                    new ZaakTypeBesluitType
                    {
                        Id = Guid.NewGuid(),
                        Owner = TestOwner,
                        ZaakTypeId = zaakTypeId,
                        BesluitTypeOmschrijving = "Old",
                    },
                ];
                var linkedBesluitType = CreateBesluitType(catalogus, "Old", new DateOnly(2020, 1, 1), null);
                expectedId = linkedBesluitType.Id;
                dbContext.BesluitTypen.AddRange(
                    linkedBesluitType,
                    CreateBesluitType(otherCatalogus, "Old", new DateOnly(2020, 1, 1), null), // same omschrijving, other catalogus: not touched
                    CreateBesluitType(catalogus, "Unrelated", new DateOnly(2020, 1, 1), null), // same catalogus, never linked: not touched
                    CreateBesluitType(catalogus, "Old", new DateOnly(2019, 1, 1), today.AddDays(-1)), // an earlier version that ended: not touched
                    CreateBesluitType(catalogus, "Old", today.AddDays(1), null) // a version that starts tomorrow: not touched
                );
                break;

            default:
                var isDeel = relation == Relation.DeelZaakTypen;
                if (isDeel)
                {
                    zaakType.ZaakTypeDeelZaakTypen =
                    [
                        new ZaakTypeDeelZaakType
                        {
                            Id = Guid.NewGuid(),
                            Owner = TestOwner,
                            ZaakTypeId = zaakTypeId,
                            DeelZaakTypeIdentificatie = "Old",
                        },
                    ];
                }
                else
                {
                    zaakType.ZaakTypeGerelateerdeZaakTypen =
                    [
                        new ZaakTypeGerelateerdeZaakType
                        {
                            Id = Guid.NewGuid(),
                            Owner = TestOwner,
                            ZaakTypeId = zaakTypeId,
                            GerelateerdeZaakTypeIdentificatie = "Old",
                        },
                    ];
                }
                var linkedZaakType = CreateZaakType(catalogus, "Old", new DateOnly(2020, 1, 1), null);
                expectedId = linkedZaakType.Id;
                dbContext.ZaakTypen.AddRange(
                    linkedZaakType,
                    CreateZaakType(otherCatalogus, "Old", new DateOnly(2020, 1, 1), null), // same identificatie, other catalogus: not touched
                    CreateZaakType(catalogus, "Unrelated", new DateOnly(2020, 1, 1), null), // same catalogus, never linked: not touched
                    CreateZaakType(catalogus, "Old", new DateOnly(2019, 1, 1), today.AddDays(-1)), // an earlier version that ended: not touched
                    CreateZaakType(catalogus, "Old", today.AddDays(1), null) // a version that starts tomorrow: not touched
                );
                break;
        }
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

        var zaakTypeDataServiceMock = new Mock<IZaakTypeDataService>();
        zaakTypeDataServiceMock
            .Setup(m => m.GetAsync(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(zaakType);

        var auditTrailFactoryMock = new Mock<IAuditTrailFactory>();
        auditTrailFactoryMock.Setup(m => m.Create(It.IsAny<AuditTrailOptions>(), It.IsAny<bool>())).Returns(new Mock<IAuditTrailService>().Object);

        var cacheInvalidatorMock = new Mock<ICacheInvalidator>();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string> { { "Application:DontSendNotificaties", "true" } }!)
            .Build();

        var sut = new UpdateZaakTypeCommandHandler(
            NullLogger<UpdateZaakTypeCommandHandler>.Instance,
            configuration,
            dbContext,
            Mock.Of<INotificatieService>(),
            uriServiceMock.Object,
            Mock.Of<IEntityUpdater<ZaakType>>(),
            conceptBusinessRuleMock.Object,
            Mock.Of<IReferentielijstenServiceAgent>(),
            authorizationContextAccessorMock.Object,
            cacheInvalidatorMock.Object,
            auditTrailFactoryMock.Object,
            zaakTypeDataServiceMock.Object
        );

        var command = new UpdateZaakTypeCommand
        {
            Id = zaakTypeId,
            Catalogus = TestCatalogusUrl,
            IsPartialUpdate = true,
            DeelZaakTypen = [], // the relation 'Old' is removed
            BesluitTypen = [], // the relation 'Old' is removed
            ZaakType = new ZaakType
            {
                Concept = true,
                SelectielijstProcestype = null,
                ZaakTypeGerelateerdeZaakTypen = [], // the relation 'Old' is removed
            },
        };

        var result = await sut.Handle(command, CancellationToken.None);

        return (result.Status, cacheInvalidatorMock, expectedId);
    }

    private static void VerifyOnlyTheLinkedTypeIsInvalidated(
        (CommandStatus Status, Mock<ICacheInvalidator> Cache, Guid ExpectedId) run,
        CacheEntity entity
    )
    {
        Assert.Equal(CommandStatus.OK, run.Status);
        run.Cache.Verify(
            c => c.InvalidateAsync(entity, It.Is<IList<Guid>>(ids => ids.Count == 1 && ids[0] == run.ExpectedId), TestOwner),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_InvalidatesOnlyTheCachedBesluitTypenOfThisCatalogusThatWereLinkedBefore()
    {
        VerifyOnlyTheLinkedTypeIsInvalidated(await RemoveTheRelationAsync(Relation.BesluitTypen), CacheEntity.BesluitType);
    }

    [Fact]
    public async Task Handle_InvalidatesOnlyTheCachedDeelZaakTypenOfThisCatalogusThatWereLinkedBefore()
    {
        VerifyOnlyTheLinkedTypeIsInvalidated(await RemoveTheRelationAsync(Relation.DeelZaakTypen), CacheEntity.ZaakType);
    }

    [Fact]
    public async Task Handle_InvalidatesOnlyTheCachedGerelateerdeZaakTypenOfThisCatalogusThatWereLinkedBefore()
    {
        VerifyOnlyTheLinkedTypeIsInvalidated(await RemoveTheRelationAsync(Relation.GerelateerdeZaakTypen), CacheEntity.ZaakType);
    }
}
