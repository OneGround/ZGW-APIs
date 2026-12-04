using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Web.Filters;
using OneGround.ZGW.Common.Web.Services;
using Xunit;

namespace OneGround.ZGW.Common.Web.UnitTests.Filters;

public class RejectNullCharactersInJsonBodyFilterTests
{
    [Fact]
    public async Task A_string_value_containing_a_null_character_is_rejected_with_a_400_naming_the_field()
    {
        var (filter, context) = Create("""{ "identificatie": "abc", "toelichting": "voor\u0000na" }""");

        var nextCalled = await Execute(filter, context);

        Assert.False(nextCalled);
        var error = AssertSingleInvalidParam(context);
        Assert.Equal("toelichting", error.Name);
        Assert.Equal(ErrorCode.Invalid, error.Code);
    }

    [Fact]
    public async Task Nested_and_array_values_are_reported_with_the_zgw_index_notation()
    {
        var (filter, context) = Create("""{ "kenmerken": [ { "bron": "ok" }, { "bron": "x\u0000" } ] }""");

        await Execute(filter, context);

        var error = AssertSingleInvalidParam(context);
        Assert.Equal("kenmerken.1.bron", error.Name);
    }

    [Fact]
    public async Task A_top_level_property_name_containing_a_null_character_is_reported_as_a_non_field_error()
    {
        var (filter, context) = Create("""{ "toe\u0000lichting": "voor\u0000na" }""");

        var nextCalled = await Execute(filter, context);

        Assert.False(nextCalled);
        var error = AssertSingleInvalidParam(context);
        Assert.Equal("nonFieldErrors", error.Name);
    }

    [Fact]
    public async Task A_nested_property_name_containing_a_null_character_is_reported_on_the_object_holding_it()
    {
        var (filter, context) = Create("""{ "kenmerken": [ { "br\u0000on": "ok" } ] }""");

        await Execute(filter, context);

        var error = AssertSingleInvalidParam(context);
        Assert.Equal("kenmerken.0", error.Name);
    }

    [Theory]
    [InlineData("""{ "toelichting": "voor na", "zaak": null, "aantal": 3, "lijst": ["a", "b"] }""")]
    [InlineData("""{ "toelichting": "an escaped backslash followed by text: \\u0000" }""")]
    [InlineData("""{ "toelichting": """)] // malformed JSON is left to model binding
    [InlineData("")]
    public async Task Bodies_without_a_null_character_are_let_through_and_remain_readable(string body)
    {
        var (filter, context) = Create(body);

        var nextCalled = await Execute(filter, context);

        Assert.True(nextCalled);
        Assert.Null(context.Result);
        using var reader = new StreamReader(context.HttpContext.Request.Body);
        Assert.Equal(body, await reader.ReadToEndAsync());
    }

    [Theory]
    [InlineData("multipart/form-data; boundary=abc")]
    [InlineData("application/octet-stream")]
    [InlineData(null)]
    public async Task Non_json_bodies_are_not_inspected(string contentType)
    {
        var (filter, context) = Create("""{ "toelichting": "voor\u0000na" }""", contentType);

        var nextCalled = await Execute(filter, context);

        Assert.True(nextCalled);
        Assert.Null(context.Result);
    }

    [Theory]
    [InlineData("application/json; charset=utf-8")]
    [InlineData("text/json")]
    [InlineData("application/merge-patch+json")]
    [InlineData("application/problem+json")]
    public async Task Json_media_types_with_parameters_or_a_json_suffix_are_inspected(string contentType)
    {
        var (filter, context) = Create("""{ "toelichting": "voor\u0000na" }""", contentType);

        var nextCalled = await Execute(filter, context);

        Assert.False(nextCalled);
        Assert.IsType<BadRequestObjectResult>(context.Result);
    }

    private static (RejectNullCharactersInJsonBodyFilter, ResourceExecutingContext) Create(string body, string contentType = "application/json")
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("localhost");
        httpContext.Request.ContentType = contentType;
        httpContext.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ResourceExecutingContext(actionContext, new List<IFilterMetadata>(), new List<IValueProviderFactory>());

        var errorResponseBuilder = new ErrorResponseBuilder(new HttpContextAccessor { HttpContext = httpContext });
        return (new RejectNullCharactersInJsonBodyFilter(errorResponseBuilder), context);
    }

    private static async Task<bool> Execute(RejectNullCharactersInJsonBodyFilter filter, ResourceExecutingContext context)
    {
        var nextCalled = false;
        await filter.OnResourceExecutionAsync(
            context,
            () =>
            {
                nextCalled = true;
                return Task.FromResult<ResourceExecutedContext>(null);
            }
        );
        return nextCalled;
    }

    private static ValidationError AssertSingleInvalidParam(ResourceExecutingContext context)
    {
        var result = Assert.IsType<BadRequestObjectResult>(context.Result);
        var response = Assert.IsType<ErrorResponse>(result.Value);
        return Assert.Single(response.InvalidParams.ToList());
    }
}
