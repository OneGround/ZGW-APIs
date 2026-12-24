using Microsoft.Extensions.DependencyInjection;
using OneGround.ZGW.Common.Web.Validations;

namespace OneGround.ZGW.Documenten.Web.Extensions;

public static class QueryAndSearchParameterValidationsExtensions
{
    public static void AddQueryAndSearchParameterValidations(this IServiceCollection services)
    {
        // Register the query parameter validation filters globally for all supported versions
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._7.Queries.GetEnkelvoudigInformatieObjectQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._5.Queries.GetAllEnkelvoudigInformatieObjectenQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._7.Queries.GetAllEnkelvoudigInformatieObjectenQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._8.Queries.GetEnkelvoudigInformatieObjectQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._8.Queries.GetAllEnkelvoudigInformatieObjectenQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._5.Queries.DownloadEnkelvoudigInformatieObjectQueryParameters>>();

        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._5.Queries.GetAllGebruiksRechtenQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._7.Queries.GetAllGebruiksRechtenQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._7.Queries.GetGebruiksRechtQueryParameters>>();

        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1.Queries.GetAllObjectInformatieObjectenQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._7.Queries.GetAllObjectInformatieObjectenQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._7.Queries.GetObjectInformatieObjectQueryParameters>>();

        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._5.Queries.GetAllVerzendingenQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._7.Queries.GetAllVerzendingenQueryParameters>>();
        services.AddScoped<ValidateQueryParametersFilter<Documenten.Contracts.v1._7.Queries.GetVerzendingQueryParameters>>();

        // Register the body parameter validation filters globally for all supported versions (HTTP POST /_zoek)
        services.AddScoped<ValidateBodyParametersFilter<Documenten.Contracts.v1._5.Requests.EnkelvoudigInformatieObjectSearchRequestDto>>();
        services.AddScoped<ValidateBodyParametersFilter<Documenten.Contracts.v1._7.Requests.EnkelvoudigInformatieObjectSearchRequestDto>>();
        services.AddScoped<ValidateBodyParametersFilter<Documenten.Contracts.v1._8.Requests.EnkelvoudigInformatieObjectSearchRequestDto>>();
    }
}
