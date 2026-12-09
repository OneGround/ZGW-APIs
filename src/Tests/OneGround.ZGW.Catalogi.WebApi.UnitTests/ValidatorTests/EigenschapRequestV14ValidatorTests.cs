using System.Linq;
using FluentValidation.TestHelper;
using OneGround.ZGW.Catalogi.Contracts.v1;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;
using OneGround.ZGW.Catalogi.Web.Validators.v1._4;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.ValidatorTests;

/// <summary>
/// Business rule ztc-015: the lengte of the specificatie of a date eigenschap is 8 (YYYYMMDD) and of a date-time eigenschap 14 (YYYYMMDDhhmmss).
/// </summary>
public class EigenschapRequestV14ValidatorTests
{
    private readonly EigenschapRequestDtoValidator _validator = new();

    private static EigenschapRequestDto Request(string formaat, string lengte, string[] waardenverzameling = null) =>
        new()
        {
            Naam = "Naam",
            Definitie = "Definitie",
            ZaakType = "http://catalogi.local/api/v1/zaaktypen/33333333-3333-3333-3333-333333333333",
            Specificatie = new EigenschapSpecificatieDto
            {
                Formaat = formaat,
                Lengte = lengte,
                Kardinaliteit = "1",
                Waardenverzameling = waardenverzameling,
            },
        };

    private static bool HasLengteError(TestValidationResult<EigenschapRequestDto> result) =>
        result.Errors.Any(e => e.PropertyName.EndsWith("lengte"));

    [Theory]
    [InlineData("datum", "8")]
    [InlineData("datum_tijd", "14")]
    [InlineData("tekst", "100")]
    [InlineData("getal", "5")]
    public void Lengte_IsValidWhenItMatchesTheFormaat(string formaat, string lengte)
    {
        Assert.False(HasLengteError(_validator.TestValidate(Request(formaat, lengte))));
    }

    [Theory]
    [InlineData("datum", "10")]
    [InlineData("datum", "14")]
    [InlineData("datum", "08")]
    [InlineData("datum_tijd", "8")]
    [InlineData("datum_tijd", "10")]
    public void Lengte_IsInvalidWhenItDoesNotMatchTheFormaatOfADate(string formaat, string lengte)
    {
        var result = _validator.TestValidate(Request(formaat, lengte));

        Assert.True(HasLengteError(result));
    }

    [Fact]
    public void Lengte_GivesADutchMessageWithTheInvalidErrorCode()
    {
        var result = _validator.TestValidate(Request("datum", "10"));

        var error = Assert.Single(result.Errors, e => e.PropertyName.EndsWith("lengte"));
        Assert.Equal("Bij formaat datum moet de lengte 8 zijn (YYYYMMDD).", error.ErrorMessage);
        Assert.Equal("invalid", error.ErrorCode);
    }

    [Theory]
    [InlineData("datum", null)]
    [InlineData("datum", "")]
    [InlineData("datum_tijd", null)]
    public void Lengte_GivesOnlyTheRequiredErrorWhenItIsMissing(string formaat, string lengte)
    {
        var result = _validator.TestValidate(Request(formaat, lengte));

        var error = Assert.Single(result.Errors, e => e.PropertyName.EndsWith("lengte"));
        Assert.DoesNotContain("moet de lengte", error.ErrorMessage);
    }

    [Fact]
    public void Waardenverzameling_StillHasToMatchTheFormaat()
    {
        static bool HasWaardenError(TestValidationResult<EigenschapRequestDto> result) =>
            result.Errors.Any(e => e.PropertyName.Contains("waardenverzameling"));

        Assert.False(HasWaardenError(new EigenschapRequestV14ValidatorTests().Validate("datum", "8", ["20220728"])));
        Assert.True(HasWaardenError(new EigenschapRequestV14ValidatorTests().Validate("datum", "8", ["2022-07-28"])));
        Assert.False(HasWaardenError(new EigenschapRequestV14ValidatorTests().Validate("datum_tijd", "14", ["20220728134022"])));
    }

    private TestValidationResult<EigenschapRequestDto> Validate(string formaat, string lengte, string[] waardenverzameling) =>
        _validator.TestValidate(Request(formaat, lengte, waardenverzameling));
}
