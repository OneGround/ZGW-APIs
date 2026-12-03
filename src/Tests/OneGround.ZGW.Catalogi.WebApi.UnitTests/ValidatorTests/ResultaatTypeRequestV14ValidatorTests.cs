using FluentValidation.TestHelper;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;
using OneGround.ZGW.Catalogi.Web.Validators.v1._4;
using Xunit;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.ValidatorTests;

/// <summary>
/// In v1.4 a resultaattype is written with the omschrijvingen of both its besluittypen and its informatieobjecttypen (the informatieobjecttypen were
/// urls in v1.3).
/// </summary>
public class ResultaatTypeRequestV14ValidatorTests
{
    private readonly ResultaatTypeRequestDtoValidator _validator = new();

    [Fact]
    public void InformatieObjectTypen_AreValidAsOmschrijvingen()
    {
        var result = _validator.TestValidate(new ResultaatTypeRequestDto { BesluitTypen = [], InformatieObjectTypen = ["Factuur", "Brief"] });

        result.ShouldNotHaveValidationErrorFor(r => r.InformatieObjectTypen);
    }

    [Fact]
    public void InformatieObjectTypen_AreOptional()
    {
        var result = _validator.TestValidate(new ResultaatTypeRequestDto { BesluitTypen = [], InformatieObjectTypen = null });

        result.ShouldNotHaveValidationErrorFor(r => r.InformatieObjectTypen);
    }

    [Fact]
    public void InformatieObjectTypen_AreInvalidAsUrls()
    {
        var result = _validator.TestValidate(
            new ResultaatTypeRequestDto { BesluitTypen = [], InformatieObjectTypen = ["http://catalogi.local/api/v1/informatieobjecttypen/1"] }
        );

        Assert.Contains(result.Errors, e => e.PropertyName.StartsWith("InformatieObjectTypen"));
    }

    [Fact]
    public void InformatieObjectTypen_AreInvalidWhenTheyContainADuplicate()
    {
        var result = _validator.TestValidate(new ResultaatTypeRequestDto { BesluitTypen = [], InformatieObjectTypen = ["Factuur", "Factuur"] });

        result.ShouldHaveValidationErrorFor(r => r.InformatieObjectTypen);
    }

    [Fact]
    public void InformatieObjectTypen_AreInvalidWhenAnOmschrijvingIsTooLong()
    {
        var result = _validator.TestValidate(new ResultaatTypeRequestDto { BesluitTypen = [], InformatieObjectTypen = [new string('a', 81)] });

        Assert.Contains(result.Errors, e => e.PropertyName.StartsWith("InformatieObjectTypen"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void InformatieObjectTypen_AreInvalidWhenAnElementIsEmpty(string element)
    {
        var result = _validator.TestValidate(new ResultaatTypeRequestDto { BesluitTypen = [], InformatieObjectTypen = [element] });

        Assert.Contains(result.Errors, e => e.PropertyName.StartsWith("InformatieObjectTypen"));
    }

    [Fact]
    public void BesluitTypen_AreOptionalAndAreOmschrijvingen()
    {
        _validator.TestValidate(new ResultaatTypeRequestDto { BesluitTypen = null }).ShouldNotHaveValidationErrorFor(r => r.BesluitTypen);
        _validator.TestValidate(new ResultaatTypeRequestDto { BesluitTypen = ["Besluit"] }).ShouldNotHaveValidationErrorFor(r => r.BesluitTypen);
        Assert.Contains(
            _validator.TestValidate(new ResultaatTypeRequestDto { BesluitTypen = ["http://catalogi.local/api/v1/besluittypen/1"] }).Errors,
            e => e.PropertyName.StartsWith("BesluitTypen")
        );
    }
}
