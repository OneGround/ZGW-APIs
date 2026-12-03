using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using OneGround.ZGW.Catalogi.Web.Authorization;
using OneGround.ZGW.Common.Authentication;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Common.Web.Services;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.Authorization;

/// <summary>
/// Business rule ztc-014 (new in 1.3.0): a request with the scope zaken.lezen or documenten.lezen is handled as if the scope catalogi.lezen was used.
/// </summary>
public class ReadScopeTests
{
    private static readonly string[] _expectedReadScopes = ["catalogi.lezen", "zaken.lezen", "documenten.lezen"];

    [Fact]
    public async Task ReadScope_AsksTheResolverForTheCatalogiZakenAndDocumentenReadScopes()
    {
        string[] resolvedScopes = null;
        string resolvedComponent = null;

        var resolver = new Mock<IAuthorizationResolver>();
        resolver
            .Setup(r => r.ResolveAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string[]>()))
            .Callback<string, string, string[]>(
                (_, component, scopes) =>
                {
                    resolvedComponent = component;
                    resolvedScopes = scopes;
                }
            )
            .ReturnsAsync(new AuthorizedApplication { HasAllAuthorizations = true });

        var services = new ServiceCollection()
            .AddSingleton(resolver.Object)
            .AddSingleton(Mock.Of<IErrorResponseBuilder>())
            .AddSingleton(Mock.Of<IOrganisationContextFactory>())
            .AddLogging()
            .BuildServiceProvider();

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(CustomClaimTypes.ClientId, "client"), new Claim(CustomClaimTypes.Rsin, "test-rsin")], "test")
            ),
        };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), new Dictionary<string, object>(), controller: null);
        var nextCalled = false;

        var filter = (IAsyncActionFilter)new ReadScopeAttribute().CreateInstance(services);
        await filter.OnActionExecutionAsync(
            context,
            () =>
            {
                nextCalled = true;
                return Task.FromResult(new ActionExecutedContext(actionContext, new List<IFilterMetadata>(), controller: null));
            }
        );

        Assert.True(nextCalled);
        Assert.Equal("ZTC", resolvedComponent);
        Assert.Equal(_expectedReadScopes.OrderBy(s => s), resolvedScopes.OrderBy(s => s));
    }

    [Fact]
    public void ReadActionsOfVersion13AndLater_UseTheReadScope()
    {
        // In v1.3 and v1.4 the read actions are guarded by ReadScope; a plain catalogi.lezen-only scope would not honour ztc-014
        var offenders = ControllerActions("v1._3", "v1._4")
            .Where(a => ScopesOf(a.Action).SequenceEqual(["catalogi.lezen"]))
            .Select(a => $"{a.Controller.FullName}.{a.Action.Name}")
            .ToList();

        Assert.True(offenders.Count == 0, $"Read actions that only accept catalogi.lezen: {string.Join(", ", offenders)}");
        Assert.Contains(ControllerActions("v1._4"), a => a.Action.IsDefined(typeof(ReadScopeAttribute), inherit: true));
    }

    [Fact]
    public void ReadActionsOfVersion10And12_StillOnlyAcceptCatalogiLezen()
    {
        // The rule is new in 1.3.0, so the older controllers are left as they were
        var actions = ControllerActions("v1").Where(a => a.Controller.Namespace.EndsWith(".v1")).ToList();

        Assert.NotEmpty(actions);
        Assert.DoesNotContain(actions, a => a.Action.IsDefined(typeof(ReadScopeAttribute), inherit: true));
    }

    private static string[] ScopesOf(MethodInfo action)
    {
        var attribute = action.GetCustomAttributes<BaseScopeAttribute>(inherit: true).SingleOrDefault();
        if (attribute == null)
            return [];

        var field = typeof(BaseScopeAttribute).GetField("_scopes", BindingFlags.Instance | BindingFlags.NonPublic);
        return (string[])field!.GetValue(attribute);
    }

    private static List<(Type Controller, MethodInfo Action)> ControllerActions(params string[] namespaceSegments) =>
        typeof(ReadScopeAttribute)
            .Assembly.GetTypes()
            .Where(t => t.IsPublic && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .Where(t => t.Namespace != null && t.Namespace.Contains(".Controllers.v1"))
            .Where(t => namespaceSegments.Any(s => t.Namespace.EndsWith("." + s) || (s == "v1" && t.Namespace.EndsWith(".Controllers.v1"))))
            .SelectMany(t =>
                t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .Where(m => m.IsDefined(typeof(HttpGetAttribute), inherit: true))
                    .Select(m => (Controller: t, Action: m))
            )
            .ToList();
}
