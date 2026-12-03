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
using OneGround.ZGW.Catalogi.Web.Handlers.v1._3;
using OneGround.ZGW.Common.Caching;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Handlers;
using OneGround.ZGW.Common.ServiceAgent;
using OneGround.ZGW.Common.Web;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Common.Web.Services.AuditTrail;
using OneGround.ZGW.Common.Web.Services.UriServices;
using OneGround.ZGW.Referentielijsten.Contracts.v1;
using OneGround.ZGW.Referentielijsten.Contracts.v1.Responses;
using OneGround.ZGW.Referentielijsten.ServiceAgent;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.HandlerTests;

/// <summary>
/// When the besluittypen of a resultaattype are replaced by an update, the cached besluittypen that were linked before are invalidated: the ones of the
/// catalogus of the zaaktype, with the omschrijving of an old relation, that are valid today. Nothing else.
/// </summary>
public class UpdateResultaatTypeInvalidationV13Tests
{
    private const string TestOwner = "111111111";
    private const string TestZaakTypeUrl = "http://catalogi.local/api/v1/zaaktypen/33333333-3333-3333-3333-333333333333";
    private const string SelectieLijstKlasse = "http://referentielijsten.local/api/v1/resultaten/44444444-4444-4444-4444-444444444444";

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

    [Fact]
    public async Task Handle_InvalidatesOnlyTheCachedBesluitTypenOfThisCatalogusThatWereLinkedBefore()
    {
        var zaakTypeId = Guid.NewGuid();
        var resultaatTypeId = Guid.NewGuid();
        var today = DateOnly.FromDateTime(DateTime.Now.Date);

        var dbContext = new UnitTestZtcDbContext(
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
        var otherCatalogus = new Catalogus
        {
            Id = Guid.NewGuid(),
            Owner = TestOwner,
            Domein = "OTH",
            Rsin = TestOwner,
            ContactpersoonBeheerNaam = "Test",
        };
        var zaakType = new ZaakType
        {
            Id = zaakTypeId,
            Owner = TestOwner,
            CatalogusId = catalogus.Id,
            Catalogus = catalogus,
            Doel = "Test",
            Aanleiding = "Test",
            HandelingInitiator = "Test",
            Onderwerp = "Test",
            HandelingBehandelaar = "Test",
        };
        var resultaatType = new ResultaatType
        {
            Id = resultaatTypeId,
            Owner = TestOwner,
            ZaakTypeId = zaakTypeId,
            ZaakType = zaakType,
            Omschrijving = "Test",
            ResultaatTypeOmschrijving = "Test",
            OmschrijvingGeneriek = "Test",
            SelectieLijstKlasse = SelectieLijstKlasse,
        };

        var linkedBefore = CreateBesluitType(catalogus, "Old", new DateOnly(2020, 1, 1), null);
        dbContext.Catalogussen.AddRange(catalogus, otherCatalogus);
        dbContext.ZaakTypen.Add(zaakType);
        dbContext.ResultaatTypen.Add(resultaatType);
        dbContext.ResultaatTypeBesluitTypen.Add(
            new ResultaatTypeBesluitType
            {
                Id = Guid.NewGuid(),
                Owner = TestOwner,
                ResultaatTypeId = resultaatTypeId,
                BesluitTypeOmschrijving = "Old",
            }
        );
        dbContext.BesluitTypen.AddRange(
            linkedBefore,
            CreateBesluitType(otherCatalogus, "Old", new DateOnly(2020, 1, 1), null), // same omschrijving, other catalogus: not touched
            CreateBesluitType(catalogus, "Unrelated", new DateOnly(2020, 1, 1), null), // same catalogus, never linked: not touched
            CreateBesluitType(catalogus, "Old", new DateOnly(2019, 1, 1), today.AddDays(-1)), // an earlier version that ended: not touched
            CreateBesluitType(catalogus, "Old", today.AddDays(1), null) // a version that starts tomorrow: not touched
        );
        await dbContext.SaveChangesAsync();

        var uriService = new Mock<IEntityUriService>();
        uriService.Setup(m => m.GetId(TestZaakTypeUrl)).Returns(zaakTypeId);

        var authorization = new Mock<IAuthorizationContextAccessor>();
        authorization
            .Setup(m => m.AuthorizationContext)
            .Returns(new AuthorizationContext(new AuthorizedApplication { HasAllAuthorizations = true, Rsin = TestOwner }, []));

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

        var cacheInvalidator = new Mock<ICacheInvalidator>();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string> { { "Application:DontSendNotificaties", "true" } }!)
            .Build();

        var sut = new UpdateResultaatTypeCommandHandler(
            NullLogger<UpdateResultaatTypeCommandHandler>.Instance,
            configuration,
            dbContext,
            uriService.Object,
            concept.Object,
            Mock.Of<IResultaatTypeBusinessRuleService>(),
            Mock.Of<IEntityUpdater<ResultaatType>>(),
            agent.Object,
            authorization.Object,
            cacheInvalidator.Object,
            auditTrail.Object
        );

        var result = await sut.Handle(
            new UpdateResultaatTypeCommand
            {
                Id = resultaatTypeId,
                ZaakType = TestZaakTypeUrl,
                IsPartialUpdate = true,
                BesluitTypen = [], // the relation to 'Old' is removed
                ResultaatType = new ResultaatType { SelectieLijstKlasse = SelectieLijstKlasse },
            },
            CancellationToken.None
        );

        Assert.Equal(CommandStatus.OK, result.Status);
        cacheInvalidator.Verify(
            c => c.InvalidateAsync(CacheEntity.BesluitType, It.Is<IList<Guid>>(ids => ids.Count == 1 && ids[0] == linkedBefore.Id), TestOwner),
            Times.Once
        );
    }
}
