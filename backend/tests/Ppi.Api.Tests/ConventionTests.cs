using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Ppi.Application.Abstractions;
using Ppi.Application.Dispatcher;
using Ppi.Application.Extensions;
using Ppi.Domain;
using Ppi.Infrastructure;
using Ppi.Infrastructure.Extensions;

namespace Ppi.Api.Tests;

public sealed class ConventionTests
{
    [Fact]
    public void All_classes_are_sealed()
    {
        Assembly[] assemblies =
        [
            typeof(Part).Assembly,
            typeof(IDispatcher).Assembly,
            typeof(PpiDbContext).Assembly,
            typeof(Program).Assembly,
        ];

        // Static classes count as sealed. Migrations are left out, because "dotnet ef" generates them.
        var unsealed = assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsSealed: false, IsAbstract: false })
            .Where(t => !t.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            .Where(t =>
                !t.IsSubclassOf(typeof(Migration)) && !t.IsSubclassOf(typeof(ModelSnapshot))
            )
            .Select(t => t.FullName);

        Assert.Empty(unsealed);
    }

    [Fact]
    public void All_handlers_are_registered()
    {
        var registered = new ServiceCollection()
            .AddApplication()
            .AddInfrastructure()
            .Select(s => s.ImplementationType)
            .ToHashSet();

        // Scrutor skips classes that aren't public, so a handler that is internal would show up here.
        var missing = new[] { typeof(IDispatcher).Assembly, typeof(PpiDbContext).Assembly }
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && t.GetInterfaces().Any(IsHandler) && !registered.Contains(t))
            .Select(t => t.FullName);

        Assert.Empty(missing);
    }

    private static bool IsHandler(Type type) =>
        type.IsGenericType
        && (
            type.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
            || type.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)
        );
}
