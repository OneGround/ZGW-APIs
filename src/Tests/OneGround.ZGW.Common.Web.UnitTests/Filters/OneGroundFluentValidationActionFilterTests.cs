using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OneGround.ZGW.Common.Contracts;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Web.Filters;
using OneGround.ZGW.Common.Web.Services;
using OneGround.ZGW.Common.Web.Validations;
using Xunit;

namespace OneGround.ZGW.Common.Web.UnitTests.Filters;

public class OneGroundFluentValidationActionFilterTests
{
    [Fact]
    public async Task An_unknown_expand_field_is_answered_with_a_404_naming_the_expand_parameter()
    {
        var (filter, context) = Create(new TestQuery { Expand = "onbekend" });

        var nextCalled = await Execute(filter, context);

        Assert.False(nextCalled);
        var result = Assert.IsType<NotFoundObjectResult>(context.Result);
        var response = Assert.IsType<ErrorResponse>(result.Value);
        Assert.Equal(StatusCodes.Status404NotFound, response.Status);
        var error = Assert.Single(response.InvalidParams.ToList());
        Assert.Equal("expand", error.Name);
        Assert.Equal(ErrorCode.InvalidExpandField, error.Code);
    }

    [Fact]
    public async Task Every_unknown_expand_field_is_reported_in_the_404()
    {
        var (filter, context) = Create(new TestQuery { Expand = "onbekend,ookonbekend,zaaktype" });

        await Execute(filter, context);

        var result = Assert.IsType<NotFoundObjectResult>(context.Result);
        var response = Assert.IsType<ErrorResponse>(result.Value);
        Assert.Equal(2, response.InvalidParams.Count());
    }

    [Fact]
    public async Task A_supported_expand_field_is_let_through()
    {
        var (filter, context) = Create(new TestQuery { Expand = "zaaktype" });

        var nextCalled = await Execute(filter, context);

        Assert.True(nextCalled);
        Assert.Null(context.Result);
    }

    [Fact]
    public async Task Other_validation_errors_are_still_answered_with_a_400()
    {
        var (filter, context) = Create(new TestQuery { Naam = "", Expand = "zaaktype" });

        var nextCalled = await Execute(filter, context);

        Assert.False(nextCalled);
        Assert.IsType<BadRequestObjectResult>(context.Result);
    }

    [Fact]
    public async Task An_unknown_expand_field_combined_with_another_validation_error_is_still_a_400()
    {
        var (filter, context) = Create(new TestQuery { Naam = "", Expand = "onbekend" });

        await Execute(filter, context);

        var result = Assert.IsType<BadRequestObjectResult>(context.Result);
        var response = Assert.IsType<ErrorResponse>(result.Value);
        Assert.Equal(2, response.InvalidParams.Count());
    }

    [Fact]
    public async Task A_disabled_expand_is_still_answered_with_a_400()
    {
        var (filter, context) = Create(new DisabledExpandQuery { Expand = "zaaktype" });

        await Execute(filter, context);

        var result = Assert.IsType<BadRequestObjectResult>(context.Result);
        var response = Assert.IsType<ErrorResponse>(result.Value);
        Assert.Equal(ErrorCode.DisabledExpand, Assert.Single(response.InvalidParams.ToList()).Code);
    }

    [Fact]
    public async Task An_unknown_expand_on_an_operation_with_expand_disabled_is_answered_with_a_404()
    {
        // Same rule order as the real query validators: the unknown-field check runs first and stops the cascade,
        // so the disabled-expand rule never adds a second error that would turn the answer into a 400.
        var (filter, context) = Create(new CascadedQuery { Expand = "onbekend" });

        await Execute(filter, context);

        var result = Assert.IsType<NotFoundObjectResult>(context.Result);
        var response = Assert.IsType<ErrorResponse>(result.Value);
        Assert.Equal(ErrorCode.InvalidExpandField, Assert.Single(response.InvalidParams.ToList()).Code);
    }

    [Fact]
    public async Task A_known_expand_on_an_operation_with_expand_disabled_is_still_answered_with_a_400()
    {
        var (filter, context) = Create(new CascadedQuery { Expand = "zaaktype" });

        await Execute(filter, context);

        var result = Assert.IsType<BadRequestObjectResult>(context.Result);
        var response = Assert.IsType<ErrorResponse>(result.Value);
        Assert.Equal(ErrorCode.DisabledExpand, Assert.Single(response.InvalidParams.ToList()).Code);
    }

    private static (OneGroundFluentValidationActionFilter, ActionExecutingContext) Create(object argument)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("localhost");

        var services = new ServiceCollection();
        services.AddSingleton<IValidator<TestQuery>, TestQueryValidator>();
        services.AddSingleton<IValidator<DisabledExpandQuery>, DisabledExpandQueryValidator>();
        services.AddSingleton<IValidator<CascadedQuery>, CascadedQueryValidator>();
        var serviceProvider = services.BuildServiceProvider();

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ActionExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object> { ["queryParameters"] = argument },
            controller: new object()
        );

        var errorResponseBuilder = new ErrorResponseBuilder(new HttpContextAccessor { HttpContext = httpContext });
        return (new OneGroundFluentValidationActionFilter(serviceProvider, errorResponseBuilder), context);
    }

    private static async Task<bool> Execute(OneGroundFluentValidationActionFilter filter, ActionExecutingContext context)
    {
        var nextCalled = false;
        await filter.OnActionExecutionAsync(
            context,
            () =>
            {
                nextCalled = true;
                return Task.FromResult<ActionExecutedContext>(null);
            }
        );
        return nextCalled;
    }

    private class TestQuery : IExpandParameter
    {
        public string Naam { get; set; } = "ok";
        public string Expand { get; set; }
    }

    private class TestQueryValidator : AbstractValidator<TestQuery>
    {
        public TestQueryValidator()
        {
            RuleFor(x => x.Naam).NotEmpty();
            RuleFor(x => x.Expand).ExpandsValid(["zaaktype"]);
        }
    }

    private class CascadedQuery : IExpandParameter
    {
        public string Expand { get; set; }
    }

    private class CascadedQueryValidator : ZGWValidator<CascadedQuery>
    {
        public CascadedQueryValidator()
        {
            CascadeRuleFor(x => x.Expand).ExpandsValid(["zaaktype"]).IsExpandEnabled("none");
        }
    }

    private class DisabledExpandQuery : IExpandParameter
    {
        public string Expand { get; set; }
    }

    private class DisabledExpandQueryValidator : AbstractValidator<DisabledExpandQuery>
    {
        public DisabledExpandQueryValidator()
        {
            RuleFor(x => x.Expand).IsExpandEnabled("none");
        }
    }
}
