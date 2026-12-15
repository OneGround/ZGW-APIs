using System;
using System.Linq;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Web.Services;
using OneGround.ZGW.Common.Web.Validations;

namespace OneGround.ZGW.Common.Web.Filters;

public class OneGroundFluentValidationActionFilter : IAsyncActionFilter
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IErrorResponseBuilder _errorResponseBuilder;

    public OneGroundFluentValidationActionFilter(IServiceProvider serviceProvider, IErrorResponseBuilder errorResponseBuilder)
    {
        _serviceProvider = serviceProvider;
        _errorResponseBuilder = errorResponseBuilder;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.ActionArguments.Count == 0)
        {
            await next();
            return;
        }

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument == null)
                continue;

            var argumentType = argument.GetType();
            var validatorType = typeof(IValidator<>).MakeGenericType(argumentType);
            var validator = (IValidator)_serviceProvider.GetService(validatorType);

            if (validator is null)
                continue;

            var validationContextType = typeof(ValidationContext<>).MakeGenericType(argumentType);
            var validationContext = (IValidationContext)Activator.CreateInstance(validationContextType, argument);

            var result = await validator.ValidateAsync(validationContext);

            if (result is not { IsValid: false })
                continue;

            // The standard requires a 404 when an expand parameter is not a valid attribute of the requested resource.
            // Any other validation error takes precedence, so the caller is told about everything that is wrong with a 400.
            context.Result = result.Errors.All(e => e.ErrorCode == ErrorCode.InvalidExpandField)
                ? _errorResponseBuilder.NotFound(result.ToValidationErrors())
                : _errorResponseBuilder.BadRequest(result);

            return;
        }

        await next();
    }
}
