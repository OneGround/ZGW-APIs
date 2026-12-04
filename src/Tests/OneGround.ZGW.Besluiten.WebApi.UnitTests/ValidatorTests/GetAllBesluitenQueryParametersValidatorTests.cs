using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OneGround.ZGW.Besluiten.Contracts.v1.Queries;
using OneGround.ZGW.Besluiten.Web;
using Xunit;

namespace OneGround.ZGW.Besluiten.WebApi.UnitTests.ValidatorTests;

/// <summary>
/// The host registers validators by assembly scan and the validation filter resolves a single <see cref="IValidator{T}"/> per argument,
/// so the validator under test is resolved the same way instead of being constructed directly.
/// </summary>
public class GetAllBesluitenQueryParametersValidatorTests
{
    private static IValidator<GetAllBesluitenQueryParameters> ResolveValidator()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string> { ["Application:ExpandSettings:List"] = "all" })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddValidatorsFromAssembly(typeof(Startup).Assembly, lifetime: ServiceLifetime.Singleton);

        return services.BuildServiceProvider().GetRequiredService<IValidator<GetAllBesluitenQueryParameters>>();
    }

    [Fact]
    public void Valid_filters_are_accepted()
    {
        var result = ResolveValidator()
            .Validate(
                new GetAllBesluitenQueryParameters
                {
                    BesluitType = "https://catalogi.example.com/api/v1/besluittypen/9f2a6b1e-2c1f-4d5e-8a3b-1c2d3e4f5a6b",
                    Zaak = "https://zaken.example.com/api/v1/zaken/1b2c3d4e-5f6a-4b7c-8d9e-0f1a2b3c4d5e",
                    VerantwoordelijkeOrganisatie = "000000012",
                    Expand = "besluittype",
                }
            );

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Invalid_besluittype_url_is_rejected()
    {
        var result = ResolveValidator().Validate(new GetAllBesluitenQueryParameters { BesluitType = "geen-url" });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllBesluitenQueryParameters.BesluitType));
    }

    [Fact]
    public void Invalid_zaak_url_is_rejected()
    {
        var result = ResolveValidator().Validate(new GetAllBesluitenQueryParameters { Zaak = "geen-url" });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllBesluitenQueryParameters.Zaak));
    }

    [Fact]
    public void Invalid_verantwoordelijkeorganisatie_rsin_is_rejected()
    {
        var result = ResolveValidator().Validate(new GetAllBesluitenQueryParameters { VerantwoordelijkeOrganisatie = "12345" });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllBesluitenQueryParameters.VerantwoordelijkeOrganisatie));
    }

    [Fact]
    public void Invalid_expand_is_rejected()
    {
        var result = ResolveValidator().Validate(new GetAllBesluitenQueryParameters { Expand = "onbekend" });

        Assert.Contains(result.Errors, e => e.PropertyName == "expand");
    }

    [Fact]
    public void Every_validated_type_has_a_single_validator()
    {
        // Note: with two validators for one type only the last registered one runs, so the rules of the other are silently skipped
        var duplicates = typeof(Startup)
            .Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .SelectMany(t =>
                t.GetInterfaces()
                    .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>))
                    .Select(i => (Validated: i.GetGenericArguments()[0], Validator: t))
            )
            .GroupBy(x => x.Validated)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key.FullName}: {string.Join(", ", g.Select(x => x.Validator.Name))}");

        Assert.Empty(duplicates);
    }
}
