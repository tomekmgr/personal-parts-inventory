using Microsoft.Extensions.DependencyInjection;

namespace Ppi.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use cases. The CQRS dispatcher and its handlers belong here.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services) => services;
}
