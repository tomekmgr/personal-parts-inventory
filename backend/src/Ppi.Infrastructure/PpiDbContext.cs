using Microsoft.EntityFrameworkCore;
using Ppi.Domain;

namespace Ppi.Infrastructure;

public sealed class PpiDbContext(DbContextOptions<PpiDbContext> options) : DbContext(options)
{
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<PriceSettings> PriceSettings => Set<PriceSettings>();
    public DbSet<PhaseSettings> PhaseSettings => Set<PhaseSettings>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectLine> ProjectLines => Set<ProjectLine>();
    public DbSet<ProjectFlow> ProjectFlows => Set<ProjectFlow>();
    public DbSet<ProjectDrawing> ProjectDrawings => Set<ProjectDrawing>();
    public DbSet<FixedCost> FixedCosts => Set<FixedCost>();
    public DbSet<AssemblyRun> AssemblyRuns => Set<AssemblyRun>();
    public DbSet<AssemblyStep> AssemblySteps => Set<AssemblyStep>();
    public DbSet<AssemblyDrawing> AssemblyDrawings => Set<AssemblyDrawing>();
    public DbSet<FinishedBoard> FinishedBoards => Set<FinishedBoard>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<PartVendor> PartVendors => Set<PartVendor>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<ReceivedBag> ReceivedBags => Set<ReceivedBag>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PpiDbContext).Assembly);
}
