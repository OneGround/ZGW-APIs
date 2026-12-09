using System.Linq;
using FluentValidation.TestHelper;
using Xunit;
using V13Validators = OneGround.ZGW.Catalogi.Web.Validators.v1._3;
using V14Request = OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;
using V14Validators = OneGround.ZGW.Catalogi.Web.Validators.v1._4;

namespace OneGround.ZGW.Catalogi.WebApi.UnitTests.ValidatorTests;

/// <summary>
/// In v1.4 <c>deelzaaktypen</c> is optional in the request of a zaaktype (it is required in v1.3).
/// </summary>
public class ZaakTypeRequestV14ValidatorTests
{
    private readonly V14Validators.ZaakTypeRequestValidator _validator = new();

    private static bool HasDeelZaakTypenError(TestValidationResult<V14Request.ZaakTypeRequestDto> result) =>
        result.Errors.Any(e => e.PropertyName.StartsWith("deelzaaktypen"));

    [Fact]
    public void DeelZaakTypen_AreOptional()
    {
        Assert.False(HasDeelZaakTypenError(_validator.TestValidate(new V14Request.ZaakTypeRequestDto { DeelZaakTypen = null })));
        Assert.False(HasDeelZaakTypenError(_validator.TestValidate(new V14Request.ZaakTypeRequestDto { DeelZaakTypen = [] })));
    }

    [Fact]
    public void DeelZaakTypen_AreValidAsIdentificaties()
    {
        Assert.False(HasDeelZaakTypenError(_validator.TestValidate(new V14Request.ZaakTypeRequestDto { DeelZaakTypen = ["ZT-1", "ZT-2"] })));
    }

    [Fact]
    public void DeelZaakTypen_StillHaveToBeDistinctAndNoUrls()
    {
        Assert.True(HasDeelZaakTypenError(_validator.TestValidate(new V14Request.ZaakTypeRequestDto { DeelZaakTypen = ["ZT-1", "ZT-1"] })));
        Assert.True(
            HasDeelZaakTypenError(
                _validator.TestValidate(new V14Request.ZaakTypeRequestDto { DeelZaakTypen = ["http://catalogi.local/api/v1/zaaktypen/1"] })
            )
        );
        Assert.True(HasDeelZaakTypenError(_validator.TestValidate(new V14Request.ZaakTypeRequestDto { DeelZaakTypen = [null] })));
    }

    [Fact]
    public void DeelZaakTypen_AreStillRequiredInV13()
    {
        var result = new V13Validators.ZaakTypeRequestValidator().TestValidate(
            new OneGround.ZGW.Catalogi.Contracts.v1._3.Requests.ZaakTypeRequestDto { DeelZaakTypen = null }
        );

        Assert.Contains(result.Errors, e => e.PropertyName.StartsWith("deelzaaktypen"));
    }
}
