using System.Linq;
using FluentValidation.TestHelper;
using OneGround.ZGW.Catalogi.Web.Contracts.v1._4;
using Xunit;
using V13Request = OneGround.ZGW.Catalogi.Contracts.v1._3.Requests;
using V13Validators = OneGround.ZGW.Catalogi.Web.Validators.v1._3;
using V14Request = OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;
using V14Validators = OneGround.ZGW.Catalogi.Web.Validators.v1._4;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.ValidatorTests;

/// <summary>
/// In v1.4 the versiedatum of a zaaktype and the beginGeldigheid of a zaakobjecttype are optional in the request (both are deprecated). In v1.3 they are
/// still required.
/// </summary>
public class OptionalDatesV14ValidatorTests
{
    private static bool Has(FluentValidation.Results.ValidationResult result, string property) =>
        result.Errors.Any(e => e.PropertyName.EndsWith(property));

    [Theory]
    [InlineData(null)]
    [InlineData("2020-01-06")]
    public void ZaakType_VersieDatum_IsOptionalInV14(string versieDatum)
    {
        var result = new V14Validators.ZaakTypeRequestValidator().Validate(new V14Request.ZaakTypeRequestDto { VersieDatum = versieDatum });

        Assert.False(Has(result, "VersieDatum"));
    }

    [Fact]
    public void ZaakType_VersieDatum_MustStillBeADateWhenGiven()
    {
        var result = new V14Validators.ZaakTypeRequestValidator().Validate(new V14Request.ZaakTypeRequestDto { VersieDatum = "not-a-date" });

        Assert.True(Has(result, "VersieDatum"));
    }

    [Fact]
    public void ZaakType_VersieDatum_IsStillRequiredInV13()
    {
        var result = new V13Validators.ZaakTypeRequestValidator().Validate(new V13Request.ZaakTypeRequestDto { VersieDatum = null });

        Assert.True(Has(result, "VersieDatum"));
    }

    [Theory]
    [InlineData(null, "2020-01-06")]
    [InlineData("", "2020-01-06")]
    [InlineData("  ", "2020-01-06")]
    [InlineData("2021-03-04", "2021-03-04")]
    public void ZaakType_ApplyDefaults_UsesTheBeginGeldigheidWhenTheVersieDatumIsMissing(string versieDatum, string expected)
    {
        var request = new V14Request.ZaakTypeRequestDto { BeginGeldigheid = "2020-01-06", VersieDatum = versieDatum };

        // A given versiedatum is kept: only a missing one is the beginGeldigheid
        var result = request.ApplyDefaults();

        Assert.Same(request, result);
        Assert.Equal(expected, result.VersieDatum);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("2020-01-02")]
    public void ZaakObjectType_BeginGeldigheid_IsOptionalInV14(string beginGeldigheid)
    {
        var result = new V14Validators.ZaakObjectTypeRequestValidator().Validate(
            new V14Request.ZaakObjectTypeRequestDto { BeginGeldigheid = beginGeldigheid }
        );

        Assert.False(Has(result, "BeginGeldigheid"));
    }

    [Fact]
    public void ZaakObjectType_BeginGeldigheid_MustStillBeADateWhenGiven()
    {
        var result = new V14Validators.ZaakObjectTypeRequestValidator().Validate(
            new V14Request.ZaakObjectTypeRequestDto { BeginGeldigheid = "not-a-date" }
        );

        Assert.True(Has(result, "BeginGeldigheid"));
    }

    [Fact]
    public void ZaakObjectType_BeginGeldigheid_IsStillRequiredInV13()
    {
        var result = new V13Validators.ZaakObjectTypeRequestValidator().Validate(new V13Request.ZaakObjectTypeRequestDto { BeginGeldigheid = null });

        Assert.True(Has(result, "BeginGeldigheid"));
    }
}
