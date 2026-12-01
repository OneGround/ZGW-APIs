using FluentValidation;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;
using OneGround.ZGW.Catalogi.DataModel;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Web.Validations;

namespace OneGround.ZGW.Catalogi.Web.Validators.v1._4;

public class EigenschapRequestDtoValidator : ZGWValidator<EigenschapRequestDto>
{
    public EigenschapRequestDtoValidator()
    {
        CascadeRuleFor(r => r.Naam).NotNull().NotEmpty().MaximumLength(20);
        CascadeRuleFor(r => r.Definitie).NotNull().NotEmpty().MaximumLength(255);
        CascadeRuleFor(r => r.Specificatie)
            .ChildRules(validator =>
            {
                validator.CascadeRuleFor(s => s.Groep).MaximumLength(32);
                validator.CascadeRuleFor(s => s.Formaat).NotNull().IsEnumName(typeof(Formaat));
                validator.CascadeRuleFor(s => s.Lengte).NotNull().NotEmpty().MaximumLength(14);
                // Business rule ztc-015: the lengte of a date is 8 (YYYYMMDD) and of a date-time 14 (YYYYMMDDhhmmss). A missing lengte is already reported above.
                validator.When(
                    s => s.Formaat == $"{Formaat.datum}" && !string.IsNullOrEmpty(s.Lengte),
                    () =>
                        validator
                            .RuleFor(s => s.Lengte)
                            .Must(lengte => lengte == "8")
                            .WithMessage("Bij formaat datum moet de lengte 8 zijn (YYYYMMDD).")
                            .WithErrorCode(ErrorCode.Invalid)
                );
                validator.When(
                    s => s.Formaat == $"{Formaat.datum_tijd}" && !string.IsNullOrEmpty(s.Lengte),
                    () =>
                        validator
                            .RuleFor(s => s.Lengte)
                            .Must(lengte => lengte == "14")
                            .WithMessage("Bij formaat datum_tijd moet de lengte 14 zijn (YYYYMMDDhhmmss).")
                            .WithErrorCode(ErrorCode.Invalid)
                );
                validator.CascadeRuleFor(s => s.Kardinaliteit).NotNull().NotEmpty().MaximumLength(3);

                validator.When(
                    s => s.Formaat == $"{Formaat.tekst}",
                    () => validator.CascadeRuleForEach(s => s.Waardenverzameling).MaximumLength(100)
                );
                validator.When(
                    s => s.Formaat == $"{Formaat.getal}",
                    () => validator.CascadeRuleForEach(s => s.Waardenverzameling).NotNull().NotEmpty().IsDecimal()
                );
                validator.When(
                    s => s.Formaat == $"{Formaat.datum}",
                    () => validator.CascadeRuleForEach(s => s.Waardenverzameling).IsDateWithoutSeparator()
                );
                validator.When(
                    s => s.Formaat == $"{Formaat.datum_tijd}",
                    () => validator.CascadeRuleForEach(s => s.Waardenverzameling).IsDateTimeWithoutSeparator()
                );
            });
        CascadeRuleFor(r => r.Toelichting).MaximumLength(1000);
        CascadeRuleFor(r => r.ZaakType).NotNull().IsUri();
        CascadeRuleFor(r => r.StatusType).IsUri();
        CascadeRuleFor(z => z.BeginGeldigheid).IsDate(false);
        CascadeRuleFor(z => z.EindeGeldigheid).IsDate(false);
        CascadeRuleFor(z => z.BeginObject).IsDate(false);
        CascadeRuleFor(z => z.EindeObject).IsDate(false);
    }
}
