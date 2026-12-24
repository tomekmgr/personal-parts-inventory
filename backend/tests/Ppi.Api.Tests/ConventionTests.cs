using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Ppi.Domain;
using Ppi.Infrastructure;

namespace Ppi.Api.Tests;

public sealed class ConventionTests
{
    [Fact]
    public void All_classes_are_sealed()
    {
        Assembly[] assemblies =
        [
            typeof(Part).Assembly,
            typeof(Application.DependencyInjection).Assembly,
            typeof(PpiDbContext).Assembly,
            typeof(Program).Assembly,
        ];

        // Static classes count as sealed. Migrations are left out, because "dotnet ef" generates them.
        var unsealed = assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsSealed: false, IsAbstract: false })
            .Where(t => !t.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            .Where(t => !t.IsSubclassOf(typeof(Migration)) && !t.IsSubclassOf(typeof(ModelSnapshot)))
            .Select(t => t.FullName);

        Assert.Empty(unsealed);
    }
}
