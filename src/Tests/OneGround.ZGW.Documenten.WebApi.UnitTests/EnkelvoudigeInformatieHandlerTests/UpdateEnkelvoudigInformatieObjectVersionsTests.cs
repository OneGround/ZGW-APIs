using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Newtonsoft.Json;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Responses;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.DataModel;
using OneGround.ZGW.Common.Handlers;
using OneGround.ZGW.Common.ServiceAgent;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Common.Web.Services;
using OneGround.ZGW.Documenten.Contracts.v1._1.Requests;
using OneGround.ZGW.Documenten.DataModel;
using OneGround.ZGW.Documenten.Services;
using OneGround.ZGW.Documenten.Web.Concurrency;
using OneGround.ZGW.Documenten.Web.Handlers.v1._1;
using OneGround.ZGW.Documenten.WebApi.UnitTests.MappingTests;
using Polly;
using Xunit;
using UpdateV1_5Command = OneGround.ZGW.Documenten.Web.Handlers.v1._5.UpdateEnkelvoudigInformatieObjectCommand;
using UpdateV1_5Handler = OneGround.ZGW.Documenten.Web.Handlers.v1._5.UpdateEnkelvoudigInformatieObjectCommandHandler;
using UpdateV1_7Command = OneGround.ZGW.Documenten.Web.Handlers.v1._7.UpdateEnkelvoudigInformatieObjectCommand;
using UpdateV1_7Handler = OneGround.ZGW.Documenten.Web.Handlers.v1._7.UpdateEnkelvoudigInformatieObjectCommandHandler;

namespace OneGround.ZGW.Documenten.WebApi.UnitTests.EnkelvoudigeInformatieHandlerTests;

public class UpdateEnkelvoudigInformatieObjectVersionsTests
    : EnkelvoudigInformatieObjectVersionsBase<UpdateEnkelvoudigInformatieObjectCommandHandler>,
        IDisposable
{
    private readonly DrcMapperTestHost _host = new DrcMapperTestHost();
    private readonly IRequestMerger _requestMerger;

    public UpdateEnkelvoudigInformatieObjectVersionsTests(TestMocksFixture fixture)
        : base(fixture)
    {
        _requestMerger = new RequestMerger(_host.Mapper);
    }

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Existing_Document_Update_With_Base64_Inhoud_Should_Send_Notification()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m =>
                m.AddDocumentAsync(
                    "VW5pdFRlc3Qy",
                    "updated_smalldocument_1.txt",
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Document(new DocumentUrn("urn:dms:unittest:b143ec80-e893-413e-99a6-767492307e00"), 9));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject(
            "added_smalldocument.txt",
            "urn:dms:unittest:f46545e7-0a79-4047-af30-ff5afa73916f",
            8
        );

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject(
                "{ 'inhoud': 'VW5pdFRlc3Qy', 'bestandsomvang': 9, 'bestandsnaam': 'updated_smalldocument_1.txt'}"
            )
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "updated_smalldocument_1.txt"
        );

        Assert.NotNull(addedNewVersionOfDocument);

        _mockNotificatieService.Verify(m => m.NotifyAsync(It.IsAny<Notification>(), default), Times.Once);
    }

    [Fact]
    public async Task Existing_Document_Update_With_MetaOnly_Document_Should_Send_Notification()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Document(new DocumentUrn("urn:dms:unittest:99999999-9999-9999-9999-999999999999"), 9999));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject("OnlyMetaDocument", currentInhoud: null, currentBestandsomvang: 0);

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject("{ 'bestandsnaam': 'OnlyMetaDocument-2'}")
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "OnlyMetaDocument-2"
        );

        Assert.NotNull(addedNewVersionOfDocument);

        _mockNotificatieService.Verify(m => m.NotifyAsync(It.IsAny<Notification>(), default), Times.Once);
    }

    [Fact]
    public async Task Existing_Document_Update_With_Large_Document_Should_Not_Send_Notification()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m => m.InitiateMultipartUploadAsync("updated_largedocument_1.pdf", It.IsAny<DocumentMeta>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MultiPartDocument("eyJOYW1lIjoiMjAyMTA4IiwiS2V5IjoiYjllZTMyYzktMDUyMy00NTI0LWI1MDEtMzk0NDAwYzUwY2VjIn0="));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject(
            "added_largedocument.pdf",
            "urn:dms:unittest:12f97974-f0b1-47ec-bc43-a22dbc2d14fe",
            2_500_000
        );

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject(
                "{ 'inhoud': null, 'bestandsnaam': 'updated_largedocument_1.pdf', 'bestandsomvang': 2600000 }"
            )
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "updated_largedocument_1.pdf"
        );
        Assert.NotNull(addedNewVersionOfDocument);

        _mockNotificatieService.Verify(m => m.NotifyAsync(It.IsAny<Notification>(), default), Times.Never);
    }

    [Fact]
    public async Task Existing_Base64_Document_Update_With_Base64_Inhoud_And_Bestandsomvang_Should_Add_Document_v2_In_Document_Store()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m =>
                m.AddDocumentAsync(
                    "VW5pdFRlc3Qy",
                    "updated_smalldocument_1.txt",
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Document(new DocumentUrn("urn:dms:unittest:b143ec80-e893-413e-99a6-767492307e00"), 9));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject(
            "added_smalldocument.txt",
            "urn:dms:unittest:f46545e7-0a79-4047-af30-ff5afa73916f",
            8
        );

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject(
                "{ 'inhoud': 'VW5pdFRlc3Qy', 'bestandsomvang': 9, 'bestandsnaam': 'updated_smalldocument_1.txt'}"
            )
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "updated_smalldocument_1.txt"
        );

        Assert.NotNull(addedNewVersionOfDocument);
        Assert.Equal(2, addedNewVersionOfDocument.Versie);
        Assert.Equal(9, addedNewVersionOfDocument.Bestandsomvang);
        Assert.False(addedNewVersionOfDocument.InformatieObject.Locked);
        Assert.Null(addedNewVersionOfDocument.InformatieObject.Lock);
        Assert.Equal("urn:dms:unittest:b143ec80-e893-413e-99a6-767492307e00", addedNewVersionOfDocument.Inhoud);
        Assert.Empty(addedNewVersionOfDocument.BestandsDelen);

        _mockDocumentService.Verify(
            m =>
                m.AddDocumentAsync(
                    "VW5pdFRlc3Qy",
                    "updated_smalldocument_1.txt",
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Existing_Base64_Document_Keep_Base64_Inhoud_Only_Update_Bestandsnaam_Should_Not_Add_Document_In_Document_Store()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Document(new DocumentUrn("urn:dms:unittest:99999999-9999-9999-9999-999999999999"), 9999));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject(
            "added_smalldocument.txt",
            "urn:dms:unittest:f46545e7-0a79-4047-af30-ff5afa73916f",
            8
        );

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject(
                "{ 'bestandsnaam': 'added_smalldocument_meta_changed_only.txt' }"
            )
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        DumpVersies(); // tst

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "added_smalldocument_meta_changed_only.txt"
        );

        Assert.NotNull(addedNewVersionOfDocument);
        Assert.Equal(2, addedNewVersionOfDocument.Versie);
        Assert.Equal(8, addedNewVersionOfDocument.Bestandsomvang);
        Assert.False(addedNewVersionOfDocument.InformatieObject.Locked);
        Assert.Null(addedNewVersionOfDocument.InformatieObject.Lock);
        Assert.Equal("urn:dms:unittest:f46545e7-0a79-4047-af30-ff5afa73916f", addedNewVersionOfDocument.Inhoud);
        Assert.Empty(addedNewVersionOfDocument.BestandsDelen);

        _mockDocumentService.Verify(
            m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Existing_Large_Document_Document_Keep_Large_Document_Only_Update_Bestandsnaam_Should_Not_Add_Document_In_Document_Store()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Document(new DocumentUrn("urn:dms:unittest:99999999-9999-9999-9999-999999999999"), 9999));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject(
            "added_largedocument.pdf",
            "urn:dms:unittest:12f97974-f0b1-47ec-bc43-a22dbc2d14fe",
            2_500_000
        );

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject(
                "{ 'bestandsnaam': 'added_largedocument_meta_changed_only.pdf' }"
            )
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        DumpVersies(); // tst

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "added_largedocument_meta_changed_only.pdf"
        );

        Assert.NotNull(addedNewVersionOfDocument);
        Assert.Equal(2, addedNewVersionOfDocument.Versie);
        Assert.Equal(2_500_000, addedNewVersionOfDocument.Bestandsomvang);
        Assert.False(addedNewVersionOfDocument.InformatieObject.Locked); // Note: No bestandsdelen so there is no lock set
        Assert.Null(addedNewVersionOfDocument.InformatieObject.Lock); // Note: No bestandsdelen so there is no lock value
        Assert.Equal("urn:dms:unittest:12f97974-f0b1-47ec-bc43-a22dbc2d14fe", addedNewVersionOfDocument.Inhoud);
        Assert.Empty(addedNewVersionOfDocument.BestandsDelen);

        _mockDocumentService.Verify(
            m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Existing_Base64_Document_Update_With_Only_Bestandsnaam_Change_Should_Add_No_Document_In_Document_Store()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Document(new DocumentUrn("urn:dms:unittest:99999999-9999-9999-9999-999999999999"), 9999));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject(
            "added_smalldocument.txt",
            "urn:dms:unittest:f46545e7-0a79-4047-af30-ff5afa73916f",
            8
        );

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject("{ 'bestandsnaam': 'updated_smalldocument_1.txt' }")
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "updated_smalldocument_1.txt"
        );

        Assert.NotNull(addedNewVersionOfDocument);
        Assert.Equal(2, addedNewVersionOfDocument.Versie);
        Assert.Equal(8, addedNewVersionOfDocument.Bestandsomvang); // The orignal document
        Assert.False(addedNewVersionOfDocument.InformatieObject.Locked);
        Assert.Null(addedNewVersionOfDocument.InformatieObject.Lock);
        Assert.Equal("urn:dms:unittest:f46545e7-0a79-4047-af30-ff5afa73916f", addedNewVersionOfDocument.Inhoud); // The orignal document urn
        Assert.Empty(addedNewVersionOfDocument.BestandsDelen);

        _mockDocumentService.Verify(
            m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Existing_MetaOnly_Document_Update_With_MetaOnly_Document_Should_Add_Document_v2_Only_In_Database()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Document(new DocumentUrn("urn:dms:unittest:99999999-9999-9999-9999-999999999999"), 9999));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject("OnlyMetaDocument", currentInhoud: null, currentBestandsomvang: 0);

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject("{ 'bestandsnaam': 'OnlyMetaDocument-2'}")
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "OnlyMetaDocument-2"
        );

        Assert.NotNull(addedNewVersionOfDocument);
        Assert.Equal(2, addedNewVersionOfDocument.Versie);
        Assert.Equal(0, addedNewVersionOfDocument.Bestandsomvang);
        Assert.False(addedNewVersionOfDocument.InformatieObject.Locked);
        Assert.Null(addedNewVersionOfDocument.InformatieObject.Lock);
        Assert.Null(addedNewVersionOfDocument.Inhoud);
        Assert.Empty(addedNewVersionOfDocument.BestandsDelen);

        _mockDocumentService.Verify(
            m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Existing_Large_Document_Update_With_Large_Document_Should_Add_Bestandsdelen_In_Database_Add_Not_Add_Document_In_Document_Store()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m => m.InitiateMultipartUploadAsync("updated_largedocument_1.pdf", It.IsAny<DocumentMeta>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MultiPartDocument("eyJOYW1lIjoiMjAyMTA4IiwiS2V5IjoiYjllZTMyYzktMDUyMy00NTI0LWI1MDEtMzk0NDAwYzUwY2VjIn0="));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject(
            "added_largedocument.pdf",
            "urn:dms:unittest:12f97974-f0b1-47ec-bc43-a22dbc2d14fe",
            2_500_000
        );

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject(
                "{ 'inhoud': null, 'bestandsnaam': 'updated_largedocument_1.pdf', 'bestandsomvang': 2600000 }"
            )
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "updated_largedocument_1.pdf"
        );
        Assert.NotNull(addedNewVersionOfDocument);

        Assert.Equal(2, addedNewVersionOfDocument.Versie);
        Assert.Equal(2_600_000, addedNewVersionOfDocument.Bestandsomvang);
        Assert.True(addedNewVersionOfDocument.InformatieObject.Locked);
        Assert.NotEmpty(addedNewVersionOfDocument.InformatieObject.Lock);
        Assert.Null(addedNewVersionOfDocument.Inhoud);
        Assert.Equal(
            "eyJOYW1lIjoiMjAyMTA4IiwiS2V5IjoiYjllZTMyYzktMDUyMy00NTI0LWI1MDEtMzk0NDAwYzUwY2VjIn0=",
            addedNewVersionOfDocument.MultiPartDocumentId
        );
        Assert.Equal(3, addedNewVersionOfDocument.BestandsDelen.Count);

        _mockDocumentService.Verify(
            m => m.InitiateMultipartUploadAsync("updated_largedocument_1.pdf", It.IsAny<DocumentMeta>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
        _mockDocumentService.Verify(
            m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Existing_Large_Document_Update_With_Base64_Document_Should_Add_Document_v2_In_Document_Store()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m =>
                m.AddDocumentAsync(
                    "VW5pdFRlc3Qy",
                    "updated_smalldocument_1.txt",
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Document(new DocumentUrn("urn:dms:unittest:b143ec80-e893-413e-99a6-767492307e00"), 9));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject(
            "added_largedocument.pdf",
            "urn:dms:unittest:12f97974-f0b1-47ec-bc43-a22dbc2d14fe",
            2_500_000
        );

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject(
                @"{ 'inhoud': 'VW5pdFRlc3Qy', 'bestandsnaam': 'updated_smalldocument_1.txt', 'bestandsomvang': 9 }"
            )
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "updated_smalldocument_1.txt"
        );
        Assert.NotNull(addedNewVersionOfDocument);

        Assert.Equal(2, addedNewVersionOfDocument.Versie);
        Assert.Equal(9, addedNewVersionOfDocument.Bestandsomvang);
        Assert.False(addedNewVersionOfDocument.InformatieObject.Locked);
        Assert.Null(addedNewVersionOfDocument.InformatieObject.Lock);
        Assert.Equal("urn:dms:unittest:b143ec80-e893-413e-99a6-767492307e00", addedNewVersionOfDocument.Inhoud);
        Assert.Empty(addedNewVersionOfDocument.BestandsDelen);

        _mockDocumentService.Verify(
            m =>
                m.AddDocumentAsync(
                    "VW5pdFRlc3Qy",
                    "updated_smalldocument_1.txt",
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Existing_MetaOnly_Document_Update_With_Large_Document_Should_Add_Bestandsdelen_In_Database_Add_Not_Add_Document_In_Document_Store()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m => m.InitiateMultipartUploadAsync("updated_largedocument_1.pdf", It.IsAny<DocumentMeta>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MultiPartDocument("eyJOYW1lIjoiMjAyMTA4IiwiS2V5IjoiYjllZTMyYzktMDUyMy00NTI0LWI1MDEtMzk0NDAwYzUwY2VjIn0="));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject("OnlyMetaDocument", currentInhoud: null, currentBestandsomvang: 0);

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject(
                "{ 'inhoud': null, 'bestandsnaam': 'updated_largedocument_1.pdf', 'bestandsomvang': 2600000 }"
            )
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "updated_largedocument_1.pdf"
        );
        Assert.NotNull(addedNewVersionOfDocument);

        Assert.Equal(2, addedNewVersionOfDocument.Versie);
        Assert.Equal(2_600_000, addedNewVersionOfDocument.Bestandsomvang);
        Assert.True(addedNewVersionOfDocument.InformatieObject.Locked);
        Assert.NotEmpty(addedNewVersionOfDocument.InformatieObject.Lock);
        Assert.Null(addedNewVersionOfDocument.Inhoud);
        Assert.Equal(
            "eyJOYW1lIjoiMjAyMTA4IiwiS2V5IjoiYjllZTMyYzktMDUyMy00NTI0LWI1MDEtMzk0NDAwYzUwY2VjIn0=",
            addedNewVersionOfDocument.MultiPartDocumentId
        );
        Assert.Equal(3, addedNewVersionOfDocument.BestandsDelen.Count);

        _mockDocumentService.Verify(
            m => m.InitiateMultipartUploadAsync("updated_largedocument_1.pdf", It.IsAny<DocumentMeta>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
        _mockDocumentService.Verify(
            m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Existing_MetaOnly_Document_Update_With_Base64_Document_Should_Add_Document_v2_In_Document_Store()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m =>
                m.AddDocumentAsync(
                    "VW5pdFRlc3Qy",
                    "updated_smalldocument_1.txt",
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Document(new DocumentUrn("urn:dms:unittest:b143ec80-e893-413e-99a6-767492307e00"), 9));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject("OnlyMetaDocument", currentInhoud: null, currentBestandsomvang: 0);

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject(
                "{ 'inhoud': 'VW5pdFRlc3Qy', 'bestandsnaam': 'updated_smalldocument_1.txt', 'bestandsomvang': 9 }"
            )
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "updated_smalldocument_1.txt"
        );
        Assert.NotNull(addedNewVersionOfDocument);

        Assert.Equal(2, addedNewVersionOfDocument.Versie);
        Assert.Equal(9, addedNewVersionOfDocument.Bestandsomvang);
        Assert.False(addedNewVersionOfDocument.InformatieObject.Locked);
        Assert.Null(addedNewVersionOfDocument.InformatieObject.Lock);
        Assert.Equal("urn:dms:unittest:b143ec80-e893-413e-99a6-767492307e00", addedNewVersionOfDocument.Inhoud);
        Assert.Empty(addedNewVersionOfDocument.BestandsDelen);

        _mockDocumentService.Verify(
            m =>
                m.AddDocumentAsync(
                    "VW5pdFRlc3Qy",
                    "updated_smalldocument_1.txt",
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Existing_Base64_Document_Update_With_Large_Document_Should_Add_Bestandsdelen_In_Database_Add_Not_Add_Document_In_Document_Store()
    {
        // Setup

        await SetupMocksAsync();

        _mockDocumentService
            .Setup(m => m.InitiateMultipartUploadAsync("updated_largedocument_1.pdf", It.IsAny<DocumentMeta>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MultiPartDocument("eyJOYW1lIjoiMjAyMTA4IiwiS2V5IjoiYjllZTMyYzktMDUyMy00NTI0LWI1MDEtMzk0NDAwYzUwY2VjIn0="));

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject(
            "added_smalldocument.txt",
            "urn:dms:unittest:f46545e7-0a79-4047-af30-ff5afa73916f",
            8
        );

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject(
                "{ 'inhoud': null, 'bestandsnaam': 'updated_largedocument_1.pdf', 'bestandsomvang': 2600000 }"
            )
        );

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        // Act

        CommandResult<EnkelvoudigInformatieObjectVersie> result = await handler.Handle(command, new CancellationToken());

        // Assert

        Assert.Equal(CommandStatus.OK, result.Status);

        Assert.Equal(2, _mockDbContext.EnkelvoudigInformatieObjectVersies.Count());

        var addedNewVersionOfDocument = _mockDbContext.EnkelvoudigInformatieObjectVersies.SingleOrDefault(d =>
            d.Bestandsnaam == "updated_largedocument_1.pdf"
        );
        Assert.NotNull(addedNewVersionOfDocument);

        Assert.Equal(2, addedNewVersionOfDocument.Versie);
        Assert.Equal(2_600_000, addedNewVersionOfDocument.Bestandsomvang);
        Assert.True(addedNewVersionOfDocument.InformatieObject.Locked);
        Assert.NotEmpty(addedNewVersionOfDocument.InformatieObject.Lock);
        Assert.Null(addedNewVersionOfDocument.Inhoud);
        Assert.Equal(
            "eyJOYW1lIjoiMjAyMTA4IiwiS2V5IjoiYjllZTMyYzktMDUyMy00NTI0LWI1MDEtMzk0NDAwYzUwY2VjIn0=",
            addedNewVersionOfDocument.MultiPartDocumentId
        );
        Assert.Equal(3, addedNewVersionOfDocument.BestandsDelen.Count);

        _mockDocumentService.Verify(
            m => m.InitiateMultipartUploadAsync("updated_largedocument_1.pdf", It.IsAny<DocumentMeta>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
        _mockDocumentService.Verify(
            m =>
                m.AddDocumentAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentMeta>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    // Merges the partial patch onto the current entity's request-DTO shape using the real production
    // RequestMerger (backed by the same Mapster seam Startup builds), then maps the merged request
    // through to a domain Versie the same way production handlers do via IEnkelvoudigInformatieObjectMerger.
    private EnkelvoudigInformatieObjectVersie MergeWithCurrentEnkelvoudigInformatieObject(
        EnkelvoudigInformatieObject currentEnkelvoudigInformatieObject,
        object partialEnkelvoudigInformatieObjectRequest
    )
    {
        var mergedEnkelvoudigInformatieObjectRequest = _requestMerger.MergePartialUpdateToObjectRequest<
            EnkelvoudigInformatieObjectUpdateRequestDto,
            EnkelvoudigInformatieObject
        >(currentEnkelvoudigInformatieObject, partialEnkelvoudigInformatieObjectRequest);

        EnkelvoudigInformatieObjectVersie mergedEnkelvoudigInformatieObjectVersie = _host.Mapper.Map<EnkelvoudigInformatieObjectVersie>(
            mergedEnkelvoudigInformatieObjectRequest
        );

        return mergedEnkelvoudigInformatieObjectVersie;
    }

    private async Task<EnkelvoudigInformatieObject> SetupCurrentEnkelvoudigInformatieObject(
        string currentBestandsnaam,
        string currentInhoud,
        long currentBestandsomvang
    )
    {
        var enkelvoudigInformatieObjectVersie = new EnkelvoudigInformatieObjectVersie
        {
            Bestandsnaam = currentBestandsnaam,
            Inhoud = currentInhoud,
            Bestandsomvang = currentBestandsomvang,
            Versie = 1,
            InformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
            Bronorganisatie = "999990482",
            Formaat = "raw",
            Taal = "eng",
            Vertrouwelijkheidaanduiding = Common.DataModel.VertrouwelijkheidAanduiding.openbaar,
            Owner = "999993653",
        };

        var currentEnkelvoudigInformatieObject = new EnkelvoudigInformatieObject
        {
            Id = new Guid("882ff9a0-d4c8-441c-b9ac-8f3f0f46f5b4"),
            CreationTime = DateTime.UtcNow,
            LatestInformatieObjectType = "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/bddcbdcc-c4ac-45df-984f-eec70134c1d2",
            Owner = "999993653",
            Lock = null,
            Locked = false,
            LatestEnkelvoudigInformatieObjectVersie = enkelvoudigInformatieObjectVersie,
            EnkelvoudigInformatieObjectVersies = [enkelvoudigInformatieObjectVersie],
        };

        _mockDbContext.EnkelvoudigInformatieObjecten.Add(currentEnkelvoudigInformatieObject);
        await _mockDbContext.SaveChangesAsync();

        return currentEnkelvoudigInformatieObject;
    }

    [Fact]
    public async Task UpdateV1_1_SetsLatestVertrouwelijkheidAanduiding_ToVersieValue()
    {
        await SetupMocksAsync();

        var handler = CreateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject("vha_test_base.txt", currentInhoud: null, currentBestandsomvang: 0);

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject("{ 'vertrouwelijkheidaanduiding': 'intern' }")
        );
        merged.Vertrouwelijkheidaanduiding = VertrouwelijkheidAanduiding.intern;

        var command = new UpdateEnkelvoudigInformatieObjectCommand
        {
            EnkelvoudigInformatieObjectVersie = merged,
            ExistingEnkelvoudigInformatieObjectId = current.Id,
        };

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);
        var savedEio = _mockDbContext.EnkelvoudigInformatieObjecten.Single(e => e.Id == result.Result.InformatieObject.Id);
        Assert.Equal(VertrouwelijkheidAanduiding.intern, savedEio.LatestVertrouwelijkheidAanduiding);
    }

    private const string OtherInformatieObjectType =
        "http://catalogi.user.local:5011/api/v1/informatieobjecttypen/eedf605b-f0e5-4076-9cb5-52cde1e4c2ce";

    [Fact]
    public Task UpdateV1_5_WithChangedInformatieObjectType_Is_Forbidden_When_Not_Authorized_For_The_New_Type() =>
        AssertChangedInformatieObjectTypeIsForbiddenAsync<UpdateV1_5Handler, UpdateV1_5Command>(
            (versie, id) => new UpdateV1_5Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public Task UpdateV1_7_WithChangedInformatieObjectType_Is_Forbidden_When_Not_Authorized_For_The_New_Type() =>
        AssertChangedInformatieObjectTypeIsForbiddenAsync<UpdateV1_7Handler, UpdateV1_7Command>(
            (versie, id) => new UpdateV1_7Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public Task UpdateV1_5_WithChangedInformatieObjectType_Stamps_NotBackfilled_Versies_With_The_Previous_Type() =>
        AssertChangedInformatieObjectTypeStampsNotBackfilledVersiesAsync<UpdateV1_5Handler, UpdateV1_5Command>(
            (versie, id) => new UpdateV1_5Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public Task UpdateV1_7_WithChangedInformatieObjectType_Stamps_NotBackfilled_Versies_With_The_Previous_Type() =>
        AssertChangedInformatieObjectTypeStampsNotBackfilledVersiesAsync<UpdateV1_7Handler, UpdateV1_7Command>(
            (versie, id) => new UpdateV1_7Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public Task UpdateV1_5_WithSameInformatieObjectType_Differing_Only_By_TrailingSlash_Is_Not_A_Type_Change() =>
        AssertTrailingSlashIsNotATypeChangeAsync<UpdateV1_5Handler, UpdateV1_5Command>(
            (versie, id) => new UpdateV1_5Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public Task UpdateV1_7_WithSameInformatieObjectType_Differing_Only_By_TrailingSlash_Is_Not_A_Type_Change() =>
        AssertTrailingSlashIsNotATypeChangeAsync<UpdateV1_7Handler, UpdateV1_7Command>(
            (versie, id) => new UpdateV1_7Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public Task UpdateV1_5_WithChangedInformatieObjectType_SetsLatestInformatieObjectType_ToVersieValue() =>
        AssertChangedInformatieObjectTypeIsSetOnVersieAndDocumentAsync<UpdateV1_5Handler, UpdateV1_5Command>(
            (versie, id) => new UpdateV1_5Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public Task UpdateV1_7_WithChangedInformatieObjectType_SetsLatestInformatieObjectType_ToVersieValue() =>
        AssertChangedInformatieObjectTypeIsSetOnVersieAndDocumentAsync<UpdateV1_7Handler, UpdateV1_7Command>(
            (versie, id) => new UpdateV1_7Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public async Task UpdateV1_7_SetsLatestVertrouwelijkheidAanduiding_ToVersieValue()
    {
        await SetupMocksAsync();

        var handler = BuildUpdateHandler<UpdateV1_7Handler>();

        var current = await SetupCurrentEnkelvoudigInformatieObject("vha_test_base_v1_7.txt", currentInhoud: null, currentBestandsomvang: 0);

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject("{ 'vertrouwelijkheidaanduiding': 'intern' }")
        );
        merged.Vertrouwelijkheidaanduiding = VertrouwelijkheidAanduiding.intern;

        var result = await handler.Handle(
            new UpdateV1_7Command { EnkelvoudigInformatieObjectVersie = merged, ExistingEnkelvoudigInformatieObjectId = current.Id },
            CancellationToken.None
        );

        Assert.Equal(CommandStatus.OK, result.Status);
        var savedEio = _mockDbContext.EnkelvoudigInformatieObjecten.Single(e => e.Id == result.Result.InformatieObject.Id);
        Assert.Equal(VertrouwelijkheidAanduiding.intern, savedEio.LatestVertrouwelijkheidAanduiding);
    }

    private async Task AssertTrailingSlashIsNotATypeChangeAsync<THandler, TCommand>(
        Func<EnkelvoudigInformatieObjectVersie, Guid, TCommand> createCommand
    )
        where THandler : class, IRequestHandler<TCommand, CommandResult<EnkelvoudigInformatieObjectVersie>>
        where TCommand : IRequest<CommandResult<EnkelvoudigInformatieObjectVersie>>
    {
        await SetupMocksAsync();

        var current = await SetupCurrentEnkelvoudigInformatieObject("type_trailing_slash.txt", currentInhoud: null, currentBestandsomvang: 0);

        // Legacy stored value with a trailing slash; the update repeats the same type (the request mapping trims the slash)
        var typeWithoutSlash = current.LatestInformatieObjectType.TrimEnd('/');
        current.LatestInformatieObjectType = typeWithoutSlash + "/";
        await _mockDbContext.SaveChangesAsync();

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject($"{{ 'informatieobjecttype': '{typeWithoutSlash}' }}")
        );

        // Only authorized for the stored type: a (wrongly detected) type change would result in Forbidden
        _mockAuthorizationContextAccessor
            .Setup(m => m.AuthorizationContext)
            .Returns(
                new AuthorizationContext(
                    new AuthorizedApplication
                    {
                        Rsin = "999993653",
                        Authorizations =
                        [
                            new AuthorizationPermission
                            {
                                InformatieObjectType = current.LatestInformatieObjectType,
                                MaximumVertrouwelijkheidAanduiding = (int)VertrouwelijkheidAanduiding.zeer_geheim,
                                Scopes = [AuthorizationScopes.Documenten.Update],
                            },
                        ],
                    },
                    [AuthorizationScopes.Documenten.Update]
                )
            );
        var handler = BuildUpdateHandler<THandler>();

        var result = await handler.Handle(createCommand(merged, current.Id), CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);
        // Stored without trailing slash
        Assert.Equal(typeWithoutSlash, result.Result.InformatieObject.LatestInformatieObjectType);
        Assert.Equal(typeWithoutSlash, result.Result.InformatieObjectType);
    }

    private async Task AssertChangedInformatieObjectTypeIsSetOnVersieAndDocumentAsync<THandler, TCommand>(
        Func<EnkelvoudigInformatieObjectVersie, Guid, TCommand> createCommand
    )
        where THandler : class, IRequestHandler<TCommand, CommandResult<EnkelvoudigInformatieObjectVersie>>
        where TCommand : IRequest<CommandResult<EnkelvoudigInformatieObjectVersie>>
    {
        await SetupMocksAsync();

        var handler = BuildUpdateHandler<THandler>();

        var current = await SetupCurrentEnkelvoudigInformatieObject("type_change_success.txt", currentInhoud: null, currentBestandsomvang: 0);

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject($"{{ 'informatieobjecttype': '{OtherInformatieObjectType}' }}")
        );

        var result = await handler.Handle(createCommand(merged, current.Id), CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);
        Assert.Equal(OtherInformatieObjectType, result.Result.InformatieObjectType);
        var savedEio = _mockDbContext.EnkelvoudigInformatieObjecten.Single(e => e.Id == result.Result.InformatieObject.Id);
        Assert.Equal(OtherInformatieObjectType, savedEio.LatestInformatieObjectType);
    }

    [Fact]
    public Task UpdateV1_1_WithSameInformatieObjectType_Is_Forbidden_When_Vertrouwelijkheidaanduiding_Exceeds_Maximum() =>
        AssertRaisedVertrouwelijkheidaanduidingAboveMaximumIsForbiddenAsync<
            UpdateEnkelvoudigInformatieObjectCommandHandler,
            UpdateEnkelvoudigInformatieObjectCommand
        >(
            (versie, id) =>
                new UpdateEnkelvoudigInformatieObjectCommand
                {
                    EnkelvoudigInformatieObjectVersie = versie,
                    ExistingEnkelvoudigInformatieObjectId = id,
                }
        );

    [Fact]
    public Task UpdateV1_5_WithSameInformatieObjectType_Is_Forbidden_When_Vertrouwelijkheidaanduiding_Exceeds_Maximum() =>
        AssertRaisedVertrouwelijkheidaanduidingAboveMaximumIsForbiddenAsync<UpdateV1_5Handler, UpdateV1_5Command>(
            (versie, id) => new UpdateV1_5Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public Task UpdateV1_7_WithSameInformatieObjectType_Is_Forbidden_When_Vertrouwelijkheidaanduiding_Exceeds_Maximum() =>
        AssertRaisedVertrouwelijkheidaanduidingAboveMaximumIsForbiddenAsync<UpdateV1_7Handler, UpdateV1_7Command>(
            (versie, id) => new UpdateV1_7Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public Task UpdateV1_1_WithSameInformatieObjectType_Succeeds_When_Vertrouwelijkheidaanduiding_Within_Maximum() =>
        AssertRaisedVertrouwelijkheidaanduidingWithinMaximumSucceedsAsync<
            UpdateEnkelvoudigInformatieObjectCommandHandler,
            UpdateEnkelvoudigInformatieObjectCommand
        >(
            (versie, id) =>
                new UpdateEnkelvoudigInformatieObjectCommand
                {
                    EnkelvoudigInformatieObjectVersie = versie,
                    ExistingEnkelvoudigInformatieObjectId = id,
                }
        );

    [Fact]
    public Task UpdateV1_5_WithSameInformatieObjectType_Succeeds_When_Vertrouwelijkheidaanduiding_Within_Maximum() =>
        AssertRaisedVertrouwelijkheidaanduidingWithinMaximumSucceedsAsync<UpdateV1_5Handler, UpdateV1_5Command>(
            (versie, id) => new UpdateV1_5Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    [Fact]
    public Task UpdateV1_7_WithSameInformatieObjectType_Succeeds_When_Vertrouwelijkheidaanduiding_Within_Maximum() =>
        AssertRaisedVertrouwelijkheidaanduidingWithinMaximumSucceedsAsync<UpdateV1_7Handler, UpdateV1_7Command>(
            (versie, id) => new UpdateV1_7Command { EnkelvoudigInformatieObjectVersie = versie, ExistingEnkelvoudigInformatieObjectId = id }
        );

    private async Task<(
        EnkelvoudigInformatieObject current,
        THandler handler,
        EnkelvoudigInformatieObjectVersie merged
    )> SetupRaisedVertrouwelijkheidaanduidingAsync<THandler>(string bestandsnaam, VertrouwelijkheidAanduiding raisedTo)
        where THandler : class
    {
        await SetupMocksAsync();

        var current = await SetupCurrentEnkelvoudigInformatieObject(bestandsnaam, currentInhoud: null, currentBestandsomvang: 0);

        // Authorized (update) for the current type up to and including beperkt_openbaar
        _mockAuthorizationContextAccessor
            .Setup(m => m.AuthorizationContext)
            .Returns(
                new AuthorizationContext(
                    new AuthorizedApplication
                    {
                        Rsin = "999993653",
                        Authorizations =
                        [
                            new AuthorizationPermission
                            {
                                InformatieObjectType = current.LatestInformatieObjectType,
                                MaximumVertrouwelijkheidAanduiding = (int)VertrouwelijkheidAanduiding.beperkt_openbaar,
                                Scopes = [AuthorizationScopes.Documenten.Update],
                            },
                        ],
                    },
                    [AuthorizationScopes.Documenten.Update]
                )
            );

        var handler = BuildUpdateHandler<THandler>(); // Note: the handler reads the authorization context when created

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject($"{{ 'vertrouwelijkheidaanduiding': '{raisedTo}' }}")
        );
        merged.Vertrouwelijkheidaanduiding = raisedTo;

        return (current, handler, merged);
    }

    private async Task AssertRaisedVertrouwelijkheidaanduidingAboveMaximumIsForbiddenAsync<THandler, TCommand>(
        Func<EnkelvoudigInformatieObjectVersie, Guid, TCommand> createCommand
    )
        where THandler : class, IRequestHandler<TCommand, CommandResult<EnkelvoudigInformatieObjectVersie>>
        where TCommand : IRequest<CommandResult<EnkelvoudigInformatieObjectVersie>>
    {
        var (current, handler, merged) = await SetupRaisedVertrouwelijkheidaanduidingAsync<THandler>(
            "vertrouwelijkheid_above_maximum.txt",
            VertrouwelijkheidAanduiding.geheim
        );
        var vertrouwelijkheidBefore = current.LatestVertrouwelijkheidAanduiding;

        var result = await handler.Handle(createCommand(merged, current.Id), CancellationToken.None);

        Assert.Equal(CommandStatus.Forbidden, result.Status);
        Assert.Single(_mockDbContext.EnkelvoudigInformatieObjectVersies.Where(v => v.EnkelvoudigInformatieObjectId == current.Id));
        Assert.Equal(
            vertrouwelijkheidBefore,
            _mockDbContext.EnkelvoudigInformatieObjecten.Single(e => e.Id == current.Id).LatestVertrouwelijkheidAanduiding
        );
        _mockNotificatieService.VerifyNoOtherCalls();
    }

    private async Task AssertRaisedVertrouwelijkheidaanduidingWithinMaximumSucceedsAsync<THandler, TCommand>(
        Func<EnkelvoudigInformatieObjectVersie, Guid, TCommand> createCommand
    )
        where THandler : class, IRequestHandler<TCommand, CommandResult<EnkelvoudigInformatieObjectVersie>>
        where TCommand : IRequest<CommandResult<EnkelvoudigInformatieObjectVersie>>
    {
        var (current, handler, merged) = await SetupRaisedVertrouwelijkheidaanduidingAsync<THandler>(
            "vertrouwelijkheid_within_maximum.txt",
            VertrouwelijkheidAanduiding.beperkt_openbaar
        );

        var result = await handler.Handle(createCommand(merged, current.Id), CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);
        Assert.Equal(
            VertrouwelijkheidAanduiding.beperkt_openbaar,
            _mockDbContext.EnkelvoudigInformatieObjecten.Single(e => e.Id == current.Id).LatestVertrouwelijkheidAanduiding
        );
    }

    private async Task AssertChangedInformatieObjectTypeIsForbiddenAsync<THandler, TCommand>(
        Func<EnkelvoudigInformatieObjectVersie, Guid, TCommand> createCommand
    )
        where THandler : class, IRequestHandler<TCommand, CommandResult<EnkelvoudigInformatieObjectVersie>>
        where TCommand : IRequest<CommandResult<EnkelvoudigInformatieObjectVersie>>
    {
        await SetupMocksAsync();

        var current = await SetupCurrentEnkelvoudigInformatieObject("type_change_forbidden.txt", currentInhoud: null, currentBestandsomvang: 0);

        // Only authorized (update) for the current type, not for the new one
        _mockAuthorizationContextAccessor
            .Setup(m => m.AuthorizationContext)
            .Returns(
                new AuthorizationContext(
                    new AuthorizedApplication
                    {
                        Rsin = "999993653",
                        Authorizations =
                        [
                            new AuthorizationPermission
                            {
                                InformatieObjectType = current.LatestInformatieObjectType,
                                MaximumVertrouwelijkheidAanduiding = (int)VertrouwelijkheidAanduiding.zeer_geheim,
                                Scopes = [AuthorizationScopes.Documenten.Update],
                            },
                        ],
                    },
                    [AuthorizationScopes.Documenten.Update]
                )
            );

        var handler = BuildUpdateHandler<THandler>(); // Note: the handler reads the authorization context when created

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject($"{{ 'informatieobjecttype': '{OtherInformatieObjectType}' }}")
        );

        var result = await handler.Handle(createCommand(merged, current.Id), CancellationToken.None);

        Assert.Equal(CommandStatus.Forbidden, result.Status);

        // The authorization is checked before the validation (against Catalogi) so no information about the new type is leaked
        _mockEnkvoudigInfObjBusinessRuleService.Verify(
            m =>
                m.ValidateAsync(
                    It.IsAny<EnkelvoudigInformatieObjectVersie>(),
                    It.IsAny<Guid?>(),
                    It.IsAny<bool>(),
                    It.IsAny<decimal>(),
                    It.IsAny<List<ValidationError>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    private async Task AssertChangedInformatieObjectTypeStampsNotBackfilledVersiesAsync<THandler, TCommand>(
        Func<EnkelvoudigInformatieObjectVersie, Guid, TCommand> createCommand
    )
        where THandler : class, IRequestHandler<TCommand, CommandResult<EnkelvoudigInformatieObjectVersie>>
        where TCommand : IRequest<CommandResult<EnkelvoudigInformatieObjectVersie>>
    {
        await SetupMocksAsync();

        var handler = BuildUpdateHandler<THandler>();

        var current = await SetupCurrentEnkelvoudigInformatieObject("type_change_stamp.txt", currentInhoud: null, currentBestandsomvang: 0);
        var previousInformatieObjectType = current.LatestInformatieObjectType;

        // Simulate a not yet backfilled historic version (no informatieobjecttype of its own)
        foreach (var versie in _mockDbContext.EnkelvoudigInformatieObjectVersies.Where(v => v.EnkelvoudigInformatieObjectId == current.Id))
        {
            versie.InformatieObjectType = null;
        }
        await _mockDbContext.SaveChangesAsync();

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject($"{{ 'informatieobjecttype': '{OtherInformatieObjectType}' }}")
        );

        var result = await handler.Handle(createCommand(merged, current.Id), CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);

        var versies = _mockDbContext.EnkelvoudigInformatieObjectVersies.Where(v => v.EnkelvoudigInformatieObjectId == current.Id).ToList();
        Assert.Equal(OtherInformatieObjectType, Assert.Single(versies, v => v.Versie == 2).InformatieObjectType);
        Assert.Equal(previousInformatieObjectType, Assert.Single(versies, v => v.Versie == 1).InformatieObjectType);
    }

    [Fact]
    public async Task UpdateV1_5_SetsLatestVertrouwelijkheidAanduiding_ToVersieValue()
    {
        await SetupMocksAsync();

        var handler = BuildV1_5UpdateHandler();

        var current = await SetupCurrentEnkelvoudigInformatieObject("vha_test_base_v1_5.txt", currentInhoud: null, currentBestandsomvang: 0);

        var merged = MergeWithCurrentEnkelvoudigInformatieObject(
            current,
            partialEnkelvoudigInformatieObjectRequest: JsonConvert.DeserializeObject("{ 'vertrouwelijkheidaanduiding': 'intern' }")
        );
        merged.Vertrouwelijkheidaanduiding = VertrouwelijkheidAanduiding.intern;

        var v1_5Command = new UpdateV1_5Command { EnkelvoudigInformatieObjectVersie = merged, ExistingEnkelvoudigInformatieObjectId = current.Id };

        var result = await handler.Handle(v1_5Command, CancellationToken.None);

        Assert.Equal(CommandStatus.OK, result.Status);
        var savedEio = _mockDbContext.EnkelvoudigInformatieObjecten.Single(e => e.Id == result.Result.InformatieObject.Id);
        Assert.Equal(VertrouwelijkheidAanduiding.intern, savedEio.LatestVertrouwelijkheidAanduiding);
    }

    private UpdateEnkelvoudigInformatieObjectCommandHandler CreateHandler()
    {
        var mockRcrpLogger = new Mock<ILogger<ResilienceConcurrencyRetryPipeline<EnkelvoudigInformatieObject>>>();
        var mockOptionsMonitor = new Mock<IOptionsMonitor<HttpRetryStrategyOptions>>();

        var retryOptions = new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 3,
            BackoffType = DelayBackoffType.Exponential,
            Delay = TimeSpan.FromSeconds(1),
        };

        mockOptionsMonitor.Setup(m => m.CurrentValue).Returns(retryOptions);

        return new UpdateEnkelvoudigInformatieObjectCommandHandler(
            logger: _mockLogger.Object,
            configuration: _configuration,
            context: _mockDbContext,
            uriService: _mockUriService.Object,
            nummerGenerator: _mockNummerGenerator.Object,
            documentServicesResolver: _mockDocumentServicesResolver.Object,
            enkelvoudigInformatieObjectBusinessRuleService: _mockEnkvoudigInfObjBusinessRuleService.Object,
            catalogiServiceAgent: _mockCatalogiServiceAgent.Object,
            auditTrailFactory: _mockAuditTrailFactory.Object,
            authorizationContextAccessor: _mockAuthorizationContextAccessor.Object,
            lockGenerator: _mockLockGenerator.Object,
            formOptions: _mockFormOptions.Object,
            notificatieService: _mockNotificatieService.Object,
            documentKenmerkenResolver: _mockDocumentKenmerkenResolver.Object,
            entityMergerFactory: _mockEntityMergerFactory.Object,
            concurrencyRetryPipeline: new ResilienceConcurrencyRetryPipeline<EnkelvoudigInformatieObject>(
                mockRcrpLogger.Object,
                mockOptionsMonitor.Object
            )
        );
    }

    private UpdateV1_5Handler BuildV1_5UpdateHandler() => BuildUpdateHandler<UpdateV1_5Handler>();

    // The v1.1, v1.5 and v1.7 update handlers have the same constructor
    private THandler BuildUpdateHandler<THandler>()
        where THandler : class
    {
        var mockRcrpLogger = new Mock<ILogger<ResilienceConcurrencyRetryPipeline<EnkelvoudigInformatieObject>>>();
        var mockOptionsMonitor = new Mock<IOptionsMonitor<HttpRetryStrategyOptions>>();
        mockOptionsMonitor
            .Setup(m => m.CurrentValue)
            .Returns(
                new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = 3,
                    BackoffType = DelayBackoffType.Exponential,
                    Delay = TimeSpan.FromSeconds(1),
                }
            );

        return (THandler)
            Activator.CreateInstance(
                typeof(THandler),
                new Mock<ILogger<THandler>>().Object,
                _configuration,
                _mockDbContext,
                _mockUriService.Object,
                _mockNummerGenerator.Object,
                _mockDocumentServicesResolver.Object,
                _mockEnkvoudigInfObjBusinessRuleService.Object,
                _mockCatalogiServiceAgent.Object,
                _mockAuditTrailFactory.Object,
                _mockAuthorizationContextAccessor.Object,
                _mockLockGenerator.Object,
                _mockFormOptions.Object,
                _mockNotificatieService.Object,
                _mockDocumentKenmerkenResolver.Object,
                _mockEntityMergerFactory.Object,
                new ResilienceConcurrencyRetryPipeline<EnkelvoudigInformatieObject>(mockRcrpLogger.Object, mockOptionsMonitor.Object)
            );
    }

    private void DumpVersies()
    {
        foreach (var versie in _mockDbContext.EnkelvoudigInformatieObjectVersies.OrderByDescending(d => d.Versie))
        {
            Debug.WriteLine($"{versie.Versie} {versie.Bestandsnaam, -45} {versie.Bestandsomvang, 9} {versie.Inhoud}");
        }
    }
}
