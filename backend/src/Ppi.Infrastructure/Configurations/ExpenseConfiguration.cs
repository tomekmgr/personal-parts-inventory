using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Name).HasMaxLength(Expense.NameLength);
        builder.Property(e => e.Amount).HasPrecision(18, Price.Decimals);
        builder.Property(e => e.Currency).HasMaxLength(3);
        builder.Property(e => e.InvoiceLine).HasMaxLength(PartLimits.ShortText);

        builder.HasIndex(e => e.Date);
        builder.HasIndex(e => e.InvoiceLine).IsUnique();
    }
}
