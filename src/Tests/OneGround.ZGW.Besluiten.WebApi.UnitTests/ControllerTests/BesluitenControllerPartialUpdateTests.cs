using System;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation.Results;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Newtonsoft.Json.Linq;
using OneGround.ZGW.Besluiten.Contracts.v1.Requests;
using OneGround.ZGW.Besluiten.DataModel;
using OneGround.ZGW.Besluiten.Web.Controllers.v1;
using OneGround.ZGW.Besluiten.Web.Handlers.v1;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Handlers;
using OneGround.ZGW.Common.Web.Expands;
using OneGround.ZGW.Common.Web.Models;
using OneGround.ZGW.Common.Web.Services;
using OneGround.ZGW.Common.Web.Validations;
using Xunit;

namespace OneGround.ZGW.Besluiten.WebApi.UnitTests.ControllerTests;

public class BesluitenControllerPartialUpdateTests
{
    [Fact]
    public async Task Patching_a_besluit_of_a_besluittype_the_client_is_not_authorized_for_is_forbidden_without_merging_or_validating()
    {
        var forbidden = new JsonResult(null) { StatusCode = 403 };
        var mediator = new Mock<IMediator>();
        var requestMerger = new Mock<IRequestMerger>();
        var validatorService = new Mock<IValidatorService>();
        var errorResponseBuilder = new Mock<IErrorResponseBuilder>();

        mediator
            .Setup(m => m.Send(It.IsAny<GetBesluitQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QueryResult<Besluit>(null, QueryStatus.Forbidden));
        errorResponseBuilder.Setup(e => e.Forbidden()).Returns(forbidden);

        var controller = new BesluitenController(
            NullLogger<BesluitenController>.Instance,
            mediator.Object,
            new Mock<MapsterMapper.IMapper>().Object,
            requestMerger.Object,
            new ConfigurationBuilder().Build(),
            new Mock<IPaginationHelper>().Object,
            validatorService.Object,
            errorResponseBuilder.Object,
            new Mock<IExpanderFactory>().Object
        );

        var result = await controller.PartialUpdateAsync(new JObject { ["toelichting"] = "x" }, Guid.NewGuid());

        Assert.Same(forbidden, result);
        requestMerger.Verify(
            m => m.MergePartialUpdateToObjectRequest<BesluitRequestDto, Besluit>(It.IsAny<Besluit>(), It.IsAny<JObject>()),
            Times.Never
        );
        validatorService.Verify(v => v.IsValid(It.IsAny<BesluitRequestDto>(), out It.Ref<ValidationResult>.IsAny), Times.Never);
        mediator.Verify(m => m.Send(It.IsAny<IRequest<CommandResult<Besluit>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
