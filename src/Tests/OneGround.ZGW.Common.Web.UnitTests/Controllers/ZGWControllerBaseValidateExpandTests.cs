using System.Collections.Generic;
using System.Linq;
using MapsterMapper;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Web.Controllers;
using OneGround.ZGW.Common.Web.Expands;
using OneGround.ZGW.Common.Web.Services;
using OneGround.ZGW.Common.Web.UnitTests.Expands;
using Xunit;

namespace OneGround.ZGW.Common.Web.UnitTests.Controllers;

public class ZGWControllerBaseValidateExpandTests
{
    private readonly TestController _controller;
    private readonly ExpandValidator<FakeExpandable> _expandValidator = new([
        new FakeResolver("zaaktype"),
        new FakeResolver("zaaktype.catalogus", parent: "zaaktype"),
    ]);

    public ZGWControllerBaseValidateExpandTests()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("localhost");

        _controller = new TestController(new ErrorResponseBuilder(new HttpContextAccessor { HttpContext = httpContext }));
    }

    [Fact]
    public void An_unknown_expand_path_is_answered_with_a_404_naming_the_expand_parameter()
    {
        var result = _controller.Validate(_expandValidator, "onbekend", "all", out var paths);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var response = Assert.IsType<ErrorResponse>(notFound.Value);
        Assert.Equal(StatusCodes.Status404NotFound, response.Status);
        var error = Assert.Single(response.InvalidParams.ToList());
        Assert.Equal("expand", error.Name);
        Assert.Contains("onbekend", error.Reason);
        Assert.Empty(paths);
    }

    [Fact]
    public void A_known_expand_path_passes_validation()
    {
        var result = _controller.Validate(_expandValidator, "zaaktype.catalogus", "all", out var paths);

        Assert.Null(result);
        Assert.Contains("zaaktype.catalogus", paths);
        Assert.Contains("zaaktype", paths);
    }

    [Fact]
    public void A_known_expand_path_that_is_disabled_on_the_operation_is_still_answered_with_a_400()
    {
        var result = _controller.Validate(_expandValidator, "zaaktype", "none", out _);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var response = Assert.IsType<ErrorResponse>(badRequest.Value);
        Assert.Equal(ErrorCode.DisabledExpand, Assert.Single(response.InvalidParams.ToList()).Code);
    }

    private sealed class TestController(IErrorResponseBuilder errorResponseBuilder)
        : ZGWControllerBase(NullLogger.Instance, Mock.Of<IMediator>(), Mock.Of<IMapper>(), errorResponseBuilder)
    {
        public IActionResult Validate(ExpandValidator<FakeExpandable> validator, string expand, string allowedExpand, out List<string> paths) =>
            ValidateExpand(validator, expand, allowedExpand, out paths);
    }
}
