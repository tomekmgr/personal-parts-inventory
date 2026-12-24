using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Ppi.Application.Parts;
using Ppi.Application.Vendors;

namespace Ppi.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IValidator<PartInput>, PartInputValidator>();
        services.AddScoped<PartService>();
        services.AddScoped<VendorService>();
        return services;
    }
}
