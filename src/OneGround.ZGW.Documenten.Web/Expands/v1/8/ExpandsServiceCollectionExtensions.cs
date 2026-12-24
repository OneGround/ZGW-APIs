using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Responses;
using OneGround.ZGW.Common.Caching;
using OneGround.ZGW.Common.Handlers;
using OneGround.ZGW.Common.Web.Expands;
using OneGround.ZGW.Common.Web.Expands.Fields;
using OneGround.ZGW.Documenten.Contracts.v1._8.Responses;
using OneGround.ZGW.Documenten.Web.Expands.v1._7;

namespace OneGround.ZGW.Documenten.Web.Expands.v1._8;

public static partial class ExpandsServiceCollectionExtensions
{
    /// <summary>
    /// Registreert de <c>fields</c>-validator (field-selectie op het zoek-endpoint, nieuw in v1.8).
    /// </summary>
    public static void AddDocumentenAPIFieldsValidators(this IServiceCollection services)
    {
        services.AddScoped(sp =>
        {
            var expandablePaths = sp.GetServices<IExpandResolver<EnkelvoudigInformatieObjectGetResponseDto>>()
                .SelectMany(r => r.AdditionalPaths.Select(a => a.Path).Prepend(r.Path));

            return new FieldsValidator<EnkelvoudigInformatieObjectGetResponseDto>(EnkelvoudigInformatieObjectFieldsSchema.Build(), expandablePaths);
        });
    }

    /// <summary>
    /// Registreert de expand resolvers, validator en engine voor het v1.8 EnkelvoudigInformatieObjectGetResponseDto.
    /// De overige resources (ObjectInformatieObject, GebruiksRecht, Verzending) zijn ongewijzigd t.o.v. v1.7 en delen de v1.7 registraties.
    /// </summary>
    public static void AddDocumentenAPIExpandsV1_8(this IServiceCollection services)
    {
        services.AddScoped<IExpandResolver<EnkelvoudigInformatieObjectGetResponseDto>, EnkelvoudigInformatieObject_InformatieObjectType_Resolver>();
        services.AddScoped<IExpandResolver<EnkelvoudigInformatieObjectGetResponseDto>>(
            _ => new InformatieObjectTypeCatalogusResolver<EnkelvoudigInformatieObjectGetResponseDto>(
                path: "informatieobjecttype.catalogus",
                parent: "informatieobjecttype"
            )
        );

        // Lichtgewicht pad-validatie voor gebruik in de controller
        services.AddScoped(sp => new ExpandValidator<EnkelvoudigInformatieObjectGetResponseDto>(
            sp.GetServices<IExpandResolver<EnkelvoudigInformatieObjectGetResponseDto>>()
        ));

        // Generieke dispatcher voor gebruik in de handlers
        services.AddScoped(sp => new ExpandEngine<EnkelvoudigInformatieObjectGetResponseDto>(
            sp.GetServices<IExpandResolver<EnkelvoudigInformatieObjectGetResponseDto>>()
        ));

        services.AddScoped<IGenericCache<EnkelvoudigInformatieObjectGetResponseDto>, GenericCache<EnkelvoudigInformatieObjectGetResponseDto>>();
    }
}
