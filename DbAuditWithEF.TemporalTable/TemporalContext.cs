using DbAuditWithEF.Utils;
using Microsoft.EntityFrameworkCore;

namespace DbAuditWithEF.TemporalTable;

public class TemporalContext : DbContext
{
    public DbSet<TemporalProduct> Products { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlServer(ConnectionStringBuilder.Get("TemporalTable"));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TemporalProduct>()
            .ToTable("Products", t => t.IsTemporal(tt =>
            {
                tt.HasPeriodStart("ValidFrom");
                tt.HasPeriodEnd("ValidTo");
                tt.UseHistoryTable("ProductsHistory");
            }));
    }
}
