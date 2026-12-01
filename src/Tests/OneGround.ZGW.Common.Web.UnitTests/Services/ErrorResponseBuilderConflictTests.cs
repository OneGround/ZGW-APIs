using System.Collections.Generic;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Web.Services;
using Xunit;

namespace OneGround.ZGW.Common.Web.UnitTests.Services;

public class ErrorResponseBuilderConflictTests
{
    private static ErrorResponseBuilder CreateBuilder()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("ztc.test");
        return new ErrorResponseBuilder(new HttpContextAccessor { HttpContext = httpContext });
    }

    [Fact]
    public void Conflict_WithACodeTitleAndDetail_GivesA409WithThoseAtTheTopLevel()
    {
        var result = CreateBuilder().Conflict("CATALOG_NOT_EMPTY", "Conflict", "De catalogus kan niet worden verwijderd omdat deze nog items bevat.");

        Assert.Equal((int)HttpStatusCode.Conflict, result.StatusCode);
        var body = Assert.IsType<ErrorResponse>(result.Value);
        Assert.Equal("CATALOG_NOT_EMPTY", body.Code);
        Assert.Equal("Conflict", body.Title);
        Assert.Equal(409, body.Status);
        Assert.Equal("De catalogus kan niet worden verwijderd omdat deze nog items bevat.", body.Detail);
        Assert.Empty(body.InvalidParams);
    }

    [Fact]
    public void Conflict_DefaultImplementationOfTheInterface_ReportsTheDetailAsANonFieldError()
    {
        // An implementation of the interface that does not know the overload (it was added later) falls back to the existing conflict response
        IEnumerable<ValidationError> reported = null;
        var builder = new Mock<IErrorResponseBuilder> { CallBase = true };
        builder
            .Setup(b => b.Conflict(It.IsAny<IEnumerable<ValidationError>>()))
            .Callback<IEnumerable<ValidationError>>(e => reported = e)
            .Returns(new JsonResult(null));

        builder.Object.Conflict("CODE", "Title", "Detail");

        var error = Assert.Single(reported ?? []);
        Assert.Equal("nonFieldErrors", error.Name);
        Assert.Equal("CODE", error.Code);
        Assert.Equal("Detail", error.Reason);
    }
}
