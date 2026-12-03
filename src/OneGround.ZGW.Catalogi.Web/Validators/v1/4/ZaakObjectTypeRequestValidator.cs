using FluentValidation;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;
using OneGround.ZGW.Common.Web.Validations;

namespace OneGround.ZGW.Catalogi.Web.Validators.v1._4;

public class ZaakObjectTypeRequestValidator : ZGWValidator<ZaakObjectTypeRequestDto>
{
    public ZaakObjectTypeRequestValidator()
    {
        CascadeRuleFor(s => s.BeginGeldigheid).IsDate(false); // Note: optional in v1.4 (deprecated); it is derived from the zaaktype when it is not given
        CascadeRuleFor(s => s.EindeGeldigheid).IsDate(false);
        CascadeRuleFor(s => s.BeginObject).IsDate(false);
        CascadeRuleFor(s => s.EindeObject).IsDate(false);
        CascadeRuleFor(s => s.ObjectType).NotNull().MaximumLength(200).IsUri();
        CascadeRuleFor(s => s.RelatieOmschrijving).NotNull().MaximumLength(80);
        CascadeRuleFor(s => s.ZaakType).IsUri();
    }
}
