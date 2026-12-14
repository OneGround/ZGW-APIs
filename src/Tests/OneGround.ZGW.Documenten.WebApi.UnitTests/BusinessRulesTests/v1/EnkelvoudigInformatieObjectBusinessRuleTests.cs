using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Responses;
using OneGround.ZGW.Catalogi.ServiceAgent.v1._4;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.ServiceAgent;
using OneGround.ZGW.Documenten.DataModel;
using OneGround.ZGW.Documenten.Web.BusinessRules.v1;
using OneGround.ZGW.Documenten.Web.Services.FileValidation;
using Xunit;

namespace OneGround.ZGW.Documenten.WebApi.UnitTests.BusinessRulesTests.v1;

public class EnkelvoudigInformatieObjectBusinessRuleTests
{
    [Fact]
    public async Task Add_With_Existing_Owner_And_Identificatie_Should_Be_Invalid()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var addEnkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObject = new EnkelvoudigInformatieObject(),
            Bronorganisatie = "2345",
            Identificatie = "DOCUMENT-2020-00000002",
            Versie = 1,
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            addEnkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: null,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.False(valid);

        var error = errors.SingleOrDefault(e => e.Code == ErrorCode.Unique);

        Assert.NotNull(error);
        Assert.Equal("identificatie", error.Name);
    }

    [Fact]
    public async Task Add_With_Unqiue_Owner_And_Identificatie_Should_Be_Valid()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var addEnkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObject = new EnkelvoudigInformatieObject(),
            Bronorganisatie = "2345",
            Identificatie = "DOCUMENT-2020-00000002",
            Versie = 1,
            Owner = "999990482",
        };

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            addEnkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: null,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.True(valid);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Patch_With_Existing_Owner_And_Identificatie_Should_Be_Invalid()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var addEnkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObject = new EnkelvoudigInformatieObject(),
            Bronorganisatie = "2345",
            Identificatie = "DOCUMENT-2020-00000002",
            Versie = 1,
            Owner = "999993653",
        };

        var existingEnkelvoudigInformatieObjectId = new Guid("f50ef517-8f97-4646-8b6e-02899eb80221");

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            addEnkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: existingEnkelvoudigInformatieObjectId,
            isPartialUpdate: true,
            apiVersie: 1.0M,
            errors
        );

        Assert.False(valid);

        var error = errors.SingleOrDefault(e => e.Code == ErrorCode.Unique);

        Assert.NotNull(error);
        Assert.Equal("identificatie", error.Name);
    }

    [Fact]
    public async Task Patch_With_Existing_Owner_And_Identificatie_Within_The_Same_Eio_Should_Be_Valid()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var addEnkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                Id = new Guid("d57b1cf4-7f37-4ebc-91d5-be9066086911"),
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                Owner = "999993653",
                Lock = "e205101a45ab4fb082a35231d63f4151",
                Locked = true,
            },
            Bronorganisatie = "1234",
            Identificatie = "DOCUMENT-2020-00000002",
            Versie = 1,
            Owner = "999993653",
        };

        var existingEnkelvoudigInformatieObjectId = new Guid("d57b1cf4-7f37-4ebc-91d5-be9066086911");

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            addEnkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: existingEnkelvoudigInformatieObjectId,
            isPartialUpdate: true,
            apiVersie: 1.0M,
            errors
        );

        Assert.True(valid);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Patch_With_Existing_Owner_And_Non_Existing_Identificatie_Should_Be_Valid()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var addEnkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                Id = new Guid("f50ef517-8f97-4646-8b6e-02899eb80221"),
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                Owner = "999993653",
                Lock = "e205101a45ab4fb082a35231d63f4151",
                Locked = true,
            },
            Bronorganisatie = "2345",
            Identificatie = "DOCUMENT-2020-00000009",
            Versie = 1,
            Owner = "999993653",
        };

        var existingEnkelvoudigInformatieObjectId = new Guid("8a92aae3-bb25-4020-be90-8ef4132ada13");

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            addEnkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: existingEnkelvoudigInformatieObjectId,
            isPartialUpdate: true,
            apiVersie: 1.0M,
            errors
        );

        Assert.True(valid);
    }

    [Fact]
    public async Task Add_With_StartDatum_And_Status_In_Bewerking_Should_Be_Invalid()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObject = new EnkelvoudigInformatieObject(),
            OntvangstDatum = DateOnly.FromDateTime(DateTime.UtcNow),
            Status = Status.in_bewerking,
            Bronorganisatie = "1234",
            Identificatie = "DOCUMENT-2020-00000002",
            Versie = 1,
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: null,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.False(valid);

        var error = errors.SingleOrDefault(e => e.Code == ErrorCode.InvalidForReceived);

        Assert.NotNull(error);
        Assert.Equal("status", error.Name);
    }

    [Fact]
    public async Task Add_New_Version_With_Changed_InformatieObjectType_Should_Be_Valid()
    {
        // The informatieobjecttype may be changed when adding a new version (drc-010 no longer forbids it)
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            Identificatie = "DOCUMENT-2020-00000009",
            InformatieObjectType = "https://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = "https://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
                Locked = true,
                Lock = "e205101a45ab4fb082a35231d63f4151",
                Owner = "999993653",
            },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var id = new Guid("d57b1cf4-7f37-4ebc-91d5-be9066086911");

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: id,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.True(valid);
    }

    [Fact]
    public async Task Add_New_Version_With_Existing_Definitief_EnkelvoudigInformatieObject_Should_Be_Invalid()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            Identificatie = "DOCUMENT-2020-00000009",
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                Locked = true,
                Lock = "e205101a45ab4fb082a35231d63f4151",
            },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var id = new Guid("ccbb1cf4-7f37-4ebc-1a71-be9066086955");

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: id,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.False(valid);

        var error = errors.SingleOrDefault(e => e.Code == ErrorCode.UpdateNotAllowed);

        Assert.NotNull(error);
        Assert.Equal("nonFieldErrors", error.Name);
    }

    [Fact]
    public async Task Add_New_Version_With_Existing_Definitief_Should_Be_Valid_If_Drc010_Is_Disabled()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService(
            inMemorySettings: new Dictionary<string, string> { { "Application:IgnoreBusinessRuleDrc010", "true" } }
        );

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                Locked = true,
                Lock = "e205101a45ab4fb082a35231d63f4151",
            },
            Bronorganisatie = "1234",
            Identificatie = "DOCUMENT-2020-00000004",
            // Change some fields within a definitive document
            Beschrijving = "Some fields may be changed for a definitive document!",
            Auteur = "Sombody else",
            Formaat = "application/pdf",
            Link = "https://somedocument/link",
            Titel = "new title",
            Taal = "EN",
            Vertrouwelijkheidaanduiding = Common.DataModel.VertrouwelijkheidAanduiding.geheim,
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var id = new Guid("ccbb1cf4-7f37-4ebc-1a71-be9066086955");

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: id,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.True(valid);
    }

    [Fact]
    public async Task Add_New_Version_Without_Lock_Should_Be_Invalid()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            Identificatie = "DOCUMENT-2020-00000009",
            InformatieObject = new EnkelvoudigInformatieObject { Locked = false, Lock = null },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var id = new Guid("f50ef517-8f97-4646-8b6e-02899eb80221");

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: id,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.False(valid);

        var error = errors.SingleOrDefault(e => e.Code == ErrorCode.InvalidForReceived);

        Assert.NotNull(error);
        Assert.Equal("status", error.Name);
    }

    [Fact]
    public async Task Add_New_Version_With_Incorrect_Lock_Should_Be_Invalid()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            Identificatie = "DOCUMENT-2020-00000009",
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                Lock = "99999999999999999999999999999999",
            },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var id = new Guid("d57b1cf4-7f37-4ebc-91d5-be9066086911");

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: id,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.False(valid);

        var error = errors.SingleOrDefault(e => e.Code == ErrorCode.IncorrectLockId);

        Assert.NotNull(error);
        Assert.Equal("nonFieldErrors", error.Name);
    }

    [Fact]
    public async Task Add_New_Version_With_Correct_Lock_Should_Be_Valid()
    {
        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService();

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            Identificatie = "DOCUMENT-2020-00000009",
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                Lock = "e205101a45ab4fb082a35231d63f4151",
            },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var id = new Guid("d57b1cf4-7f37-4ebc-91d5-be9066086911");

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: id,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.True(valid);
    }

    [Fact]
    public async Task Add_With_Unknown_InformatieObjectType_Should_Be_Invalid()
    {
        await using var mockDbContext = new DrcDbContext(await GetMockedDrcDbContext());

        var mockCatalogiServiceAgent = new Mock<ICatalogiServiceAgent>();

        mockCatalogiServiceAgent
            .Setup(m =>
                m.GetInformatieObjectTypeByUrlAsync(
                    "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
                    null
                )
            )
            .Returns(
                Task.FromResult(
                    new ServiceAgentResponse<InformatieObjectTypeResponseDto>(
                        new ErrorResponse
                        {
                            Status = (int)HttpStatusCode.NotFound,
                            Title = "Not found.",
                            Code = ErrorCode.BadUrl,
                        }
                    )
                )
            );

        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService(mockCatalogiServiceAgent);

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: null,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.False(valid);

        var error = errors.SingleOrDefault(e => e.Code == ErrorCode.BadUrl);

        Assert.NotNull(error);
        Assert.Equal("informatieobjecttype", error.Name);
    }

    [Fact]
    public async Task Add_With_ServerError_InformatieObjectType_Should_Be_Invalid()
    {
        await using var mockDbContext = new DrcDbContext(await GetMockedDrcDbContext());

        var mockCatalogiServiceAgent = new Mock<ICatalogiServiceAgent>();

        mockCatalogiServiceAgent
            .Setup(m =>
                m.GetInformatieObjectTypeByUrlAsync(
                    "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
                    null
                )
            )
            .Returns(
                Task.FromResult(
                    new ServiceAgentResponse<InformatieObjectTypeResponseDto>(
                        new ErrorResponse
                        {
                            Status = (int)HttpStatusCode.InternalServerError,
                            Title = "Server error.",
                            Code = ErrorCode.BadUrl,
                        }
                    )
                )
            );

        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService(mockCatalogiServiceAgent);

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: null,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.False(valid);

        var error = errors.SingleOrDefault(e => e.Code == ErrorCode.BadUrl);

        Assert.NotNull(error);
        Assert.Equal("informatieobjecttype", error.Name);
    }

    [Fact]
    public async Task Add_With_Concept_InformatieObjectType_Should_Be_Invalid()
    {
        await using var mockDbContext = new DrcDbContext(await GetMockedDrcDbContext());

        var mockCatalogiServiceAgent = new Mock<ICatalogiServiceAgent>();

        mockCatalogiServiceAgent
            .Setup(m =>
                m.GetInformatieObjectTypeByUrlAsync(
                    "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
                    null
                )
            )
            .Returns(
                Task.FromResult(
                    new ServiceAgentResponse<InformatieObjectTypeResponseDto>(response: new InformatieObjectTypeResponseDto { Concept = true })
                )
            );

        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService(mockCatalogiServiceAgent);

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: null,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.False(valid);

        var error = errors.SingleOrDefault(e => e.Code == ErrorCode.NotPublished);

        Assert.NotNull(error);
        Assert.Equal("informatieobjecttype", error.Name);
    }

    [Fact]
    public async Task Add_With_Ongeldige_Periode_InformatieObjectType_Should_Be_Invalid()
    {
        await using var mockDbContext = new DrcDbContext(await GetMockedDrcDbContext());

        var mockCatalogiServiceAgent = new Mock<ICatalogiServiceAgent>();

        mockCatalogiServiceAgent
            .Setup(m =>
                m.GetInformatieObjectTypeByUrlAsync(
                    "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
                    null
                )
            )
            .Returns(
                Task.FromResult(
                    new ServiceAgentResponse<InformatieObjectTypeResponseDto>(
                        response: new InformatieObjectTypeResponseDto { BeginGeldigheid = "2020-01-01", EindeGeldigheid = "2020-01-31" }
                    )
                )
            );

        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService(mockCatalogiServiceAgent);

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: null,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.False(valid);

        var error = errors.SingleOrDefault(e => e.Code == ErrorCode.Invalid);

        Assert.NotNull(error);
        Assert.Equal("informatieobjecttype", error.Name);
    }

    [Fact]
    public async Task Add_With_Known_And_Correct_InformatieObjectType_Should_Be_Valid()
    {
        await using var mockDbContext = new DrcDbContext(await GetMockedDrcDbContext());

        var mockCatalogiServiceAgent = new Mock<ICatalogiServiceAgent>();

        var beginGeldigheid = DateTime.Today.AddDays(-5).ToShortDateString();
        var eindeGeldigheid = DateTime.Today.AddDays(5).ToShortDateString();
        mockCatalogiServiceAgent
            .Setup(m =>
                m.GetInformatieObjectTypeByUrlAsync(
                    "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
                    null
                )
            )
            .Returns(
                Task.FromResult(
                    new ServiceAgentResponse<InformatieObjectTypeResponseDto>(
                        response: new InformatieObjectTypeResponseDto
                        {
                            Concept = false,
                            BeginGeldigheid = beginGeldigheid,
                            EindeGeldigheid = eindeGeldigheid,
                        }
                    )
                )
            );

        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService(mockCatalogiServiceAgent);

        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c",
            },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            enkelvoudigInformatieObjectVersie,
            existingEnkelvoudigInformatieObjectId: null,
            isPartialUpdate: false,
            apiVersie: 1.0M,
            errors
        );

        Assert.True(valid);
    }

    private const string ExistingInformatieObjectType =
        "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2";
    private const string NewInformatieObjectType =
        "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/47078cf1-5614-430f-ab84-127d7ad1ff0c";

    private static readonly Guid CatalogusDocumentId = new("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid LegacyDocumentWithoutCatalogusId = new("a1a1a1a1-0000-4000-8000-000000000002");
    private static readonly Guid ExistingCatalogusId = new("c4c4c4c4-0000-4000-8000-000000000001");

    [Fact]
    public async Task Update_With_Changed_InformatieObjectType_In_Same_Catalogus_Should_Be_Valid()
    {
        var (valid, errors) = await ValidateTypeChangeAsync(CatalogusDocumentId, newCatalogusId: ExistingCatalogusId);

        Assert.True(valid);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Update_With_Changed_InformatieObjectType_From_Other_Catalogus_Should_Be_Invalid()
    {
        var (valid, errors) = await ValidateTypeChangeAsync(CatalogusDocumentId, newCatalogusId: Guid.NewGuid());

        Assert.False(valid);
        var error = Assert.Single(errors);
        Assert.Equal("informatieobjecttype", error.Name);
        Assert.Equal(ErrorCode.UpdateNotAllowed, error.Code);
    }

    [Fact]
    public async Task Update_With_Changed_InformatieObjectType_Of_Document_Without_Catalogus_Should_Be_Valid()
    {
        // A (legacy) document without catalogus id can not be compared, so the same-catalogus check is skipped
        var (valid, errors) = await ValidateTypeChangeAsync(LegacyDocumentWithoutCatalogusId, newCatalogusId: Guid.NewGuid());

        Assert.True(valid);
        Assert.Empty(errors);
    }

    private static async Task<(bool Valid, List<ValidationError> Errors)> ValidateTypeChangeAsync(Guid existingDocumentId, Guid newCatalogusId)
    {
        var mockCatalogiServiceAgent = new Mock<ICatalogiServiceAgent>();
        mockCatalogiServiceAgent
            .Setup(m => m.GetInformatieObjectTypeByUrlAsync(NewInformatieObjectType, null))
            .ReturnsAsync(
                new ServiceAgentResponse<InformatieObjectTypeResponseDto>(
                    new InformatieObjectTypeResponseDto
                    {
                        Concept = false,
                        BeginGeldigheid = DateTime.Today.AddDays(-5).ToShortDateString(),
                        EindeGeldigheid = DateTime.Today.AddDays(5).ToShortDateString(),
                        Catalogus = $"http://catalogi.user.local:5011/api/v1/catalogussen/{newCatalogusId}",
                    }
                )
            );

        var svc = await CreateEnkelvoudigInformatieObjectBusinessRuleService(mockCatalogiServiceAgent);

        var versie = new EnkelvoudigInformatieObjectVersie
        {
            InformatieObjectType = NewInformatieObjectType,
            InformatieObject = new EnkelvoudigInformatieObject
            {
                LatestInformatieObjectType = ExistingInformatieObjectType,
                Locked = true,
                Lock = "e205101a45ab4fb082a35231d63f4151",
            },
            Owner = "999993653",
        };

        var errors = new List<ValidationError>();

        var valid = await svc.ValidateAsync(
            versie,
            existingEnkelvoudigInformatieObjectId: existingDocumentId,
            isPartialUpdate: false,
            apiVersie: 1.7M,
            errors
        );

        return (valid, errors);
    }

    private static async Task<DbContextOptions<DrcDbContext>> GetMockedDrcDbContext()
    {
        var options = new DbContextOptionsBuilder<DrcDbContext>().UseInMemoryDatabase(databaseName: $"drc-{Guid.NewGuid()}").Options;

        // Insert seed data into the database using one instance of the context
        await using var context = new UnitTestDrcDbContext(options);
        await context.Database.EnsureDeletedAsync();
        await context.Database.EnsureCreatedAsync();

        context.EnkelvoudigInformatieObjecten.Add(
            new EnkelvoudigInformatieObject
            {
                Id = new Guid("f50ef517-8f97-4646-8b6e-02899eb80221"),
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                EnkelvoudigInformatieObjectVersies =
                [
                    new EnkelvoudigInformatieObjectVersie
                    {
                        Bronorganisatie = "1234",
                        Identificatie = "DOCUMENT-2020-00000001",
                        Versie = 1,
                        Taal = string.Empty,
                        Owner = "999993653",
                    },
                ],
                Owner = "999993653",
            }
        );

        context.EnkelvoudigInformatieObjecten.Add(
            new EnkelvoudigInformatieObject
            {
                Id = new Guid("990ef517-8f97-4646-8b6e-02899eb8024a"),
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                EnkelvoudigInformatieObjectVersies =
                [
                    new EnkelvoudigInformatieObjectVersie
                    {
                        Bronorganisatie = "1234",
                        Identificatie = "DOCUMENT-2020-00000002",
                        Versie = 1,
                        Taal = string.Empty,
                        Owner = "999993653",
                    },
                ],
                Owner = "999993653",
            }
        );

        context.EnkelvoudigInformatieObjecten.Add(
            new EnkelvoudigInformatieObject
            {
                Id = new Guid("d57b1cf4-7f37-4ebc-91d5-be9066086911"),
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                EnkelvoudigInformatieObjectVersies =
                [
                    new EnkelvoudigInformatieObjectVersie
                    {
                        Bronorganisatie = "1234",
                        Identificatie = "DOCUMENT-2020-00000002",
                        Versie = 1,
                        Taal = string.Empty,
                        Owner = "999993653",
                    },
                ],
                Owner = "999993653",
                Locked = true,
                Lock = "e205101a45ab4fb082a35231d63f4151",
            }
        );

        context.EnkelvoudigInformatieObjecten.Add(
            new EnkelvoudigInformatieObject
            {
                Id = new Guid("ccbb1cf4-7f37-4ebc-1a71-be9066086955"),
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                EnkelvoudigInformatieObjectVersies =
                [
                    new EnkelvoudigInformatieObjectVersie
                    {
                        Bronorganisatie = "1234",
                        Identificatie = "DOCUMENT-2020-00000003",
                        Versie = 1,
                        Status = Status.definitief,
                        Taal = string.Empty,
                        Owner = "999993653",
                    },
                ],
                Owner = "999993653",
                Locked = true,
                Lock = "e205101a45ab4fb082a35231d63f4151",
            }
        );

        context.EnkelvoudigInformatieObjecten.Add(
            new EnkelvoudigInformatieObject
            {
                Id = new Guid("8a92aae3-bb25-4020-be90-8ef4132ada13"),
                LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
                EnkelvoudigInformatieObjectVersies =
                [
                    new EnkelvoudigInformatieObjectVersie
                    {
                        Bronorganisatie = "1234",
                        Identificatie = "DOCUMENT-2020-00000003",
                        Versie = 1,
                        Status = Status.in_bewerking,
                        Taal = string.Empty,
                        Owner = "999993653",
                    },
                ],
                Owner = "999993653",
                Locked = true,
                Lock = "e205101a45ab4fb082a35231d63f4151",
            }
        );

        // Documents to test changing the informatieobjecttype (same-catalogus rule): one with and one (legacy) without a catalogus id
        foreach (var (id, catalogusId) in new[] { (CatalogusDocumentId, ExistingCatalogusId), (LegacyDocumentWithoutCatalogusId, Guid.Empty) })
        {
            context.EnkelvoudigInformatieObjecten.Add(
                new EnkelvoudigInformatieObject
                {
                    Id = id,
                    LatestInformatieObjectType = ExistingInformatieObjectType,
                    CatalogusId = catalogusId,
                    EnkelvoudigInformatieObjectVersies =
                    [
                        new EnkelvoudigInformatieObjectVersie
                        {
                            Bronorganisatie = "1234",
                            Identificatie = $"DOCUMENT-2020-{id.ToString()[^4..]}",
                            Versie = 1,
                            Status = Status.in_bewerking,
                            Taal = string.Empty,
                            Owner = "999993653",
                        },
                    ],
                    Owner = "999993653",
                    Locked = true,
                    Lock = "e205101a45ab4fb082a35231d63f4151",
                }
            );
        }

        await context.SaveChangesAsync();

        return options;
    }

    private static async Task<IEnkelvoudigInformatieObjectBusinessRuleService> CreateEnkelvoudigInformatieObjectBusinessRuleService(
        Mock<ICatalogiServiceAgent> mockCatalogiServiceAgent = null,
        Dictionary<string, string> inMemorySettings = null
    )
    {
        var mockDbContext = new UnitTestDrcDbContext(await GetMockedDrcDbContext());

        if (mockCatalogiServiceAgent == null)
        {
            // By default every informatieobjecttype is known, published and valid
            mockCatalogiServiceAgent = new Mock<ICatalogiServiceAgent>();
            mockCatalogiServiceAgent
                .Setup(m => m.GetInformatieObjectTypeByUrlAsync(It.IsAny<string>(), null))
                .ReturnsAsync(
                    new ServiceAgentResponse<InformatieObjectTypeResponseDto>(
                        new InformatieObjectTypeResponseDto
                        {
                            Concept = false,
                            BeginGeldigheid = DateTime.Today.AddDays(-5).ToShortDateString(),
                            EindeGeldigheid = DateTime.Today.AddDays(5).ToShortDateString(),
                            Catalogus = $"http://catalogi.user.local:5011/api/v1/catalogussen/{Guid.NewGuid()}",
                        }
                    )
                );
        }

        inMemorySettings ??= new Dictionary<string, string> { { "Application:", null } };

        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(inMemorySettings).Build();

        var mockLogger = new Mock<ILogger<EnkelvoudigInformatieObjectBusinessRuleService>>();

        var mockFileValidationService = new Mock<IFileValidationService>();
        mockFileValidationService.Setup(m => m.Validate(It.IsAny<string>()));

        var svc = new EnkelvoudigInformatieObjectBusinessRuleService(
            config,
            mockLogger.Object,
            mockDbContext,
            mockCatalogiServiceAgent.Object,
            mockFileValidationService.Object
        );

        return svc;
    }
}
