using DbAuditWithEF.TemporalTable;
using Microsoft.EntityFrameworkCore;

namespace DbAuditWithEF;

public class TemporalTableTests
{
    [Fact]
    public async Task UpdateKeepsPreviousVersionInHistory()
    {
        await using var dbContext = new TemporalContext();
        var prod = new TemporalProduct() { Name = "Old Name" };
        await dbContext.Products.AddAsync(prod);
        await dbContext.SaveChangesAsync();

        prod.Name = "New Name";
        await dbContext.SaveChangesAsync();

        var history = await dbContext.Products
            .TemporalAll()
            .Where(p => p.Id == prod.Id)
            .OrderBy(p => EF.Property<DateTime>(p, "ValidFrom"))
            .Select(p => new
            {
                p.Name,
                From = EF.Property<DateTime>(p, "ValidFrom"),
                To = EF.Property<DateTime>(p, "ValidTo"),
            })
            .ToListAsync();

        Assert.Equal(["Old Name", "New Name"], history.Select(h => h.Name));
        Assert.Equal(history[0].To, history[1].From);
        Assert.Equal(DateTime.MaxValue.Date, history[1].To.Date);
    }

    [Fact]
    public async Task TemporalAsOfReturnsStateAtThatTime()
    {
        await using var dbContext = new TemporalContext();
        var prod = new TemporalProduct() { Name = "Old Name" };
        await dbContext.Products.AddAsync(prod);
        await dbContext.SaveChangesAsync();

        DateTime validFrom = await dbContext.Products
            .Where(p => p.Id == prod.Id)
            .Select(p => EF.Property<DateTime>(p, "ValidFrom"))
            .SingleAsync();

        prod.Name = "New Name";
        await dbContext.SaveChangesAsync();

        var asOf = await dbContext.Products
            .TemporalAsOf(validFrom)
            .AsNoTracking()
            .SingleAsync(p => p.Id == prod.Id);

        Assert.Equal("Old Name", asOf.Name);
    }

    [Fact]
    public async Task PeriodColumnsAreUtc()
    {
        await using var dbContext = new TemporalContext();
        var prod = new TemporalProduct() { Name = "Name" };
        await dbContext.Products.AddAsync(prod);
        await dbContext.SaveChangesAsync();

        DateTime validFrom = await dbContext.Products
            .Where(p => p.Id == prod.Id)
            .Select(p => EF.Property<DateTime>(p, "ValidFrom"))
            .SingleAsync();

        Assert.InRange(validFrom, DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddMinutes(5));
    }

    [Fact]
    public async Task DeleteKeepsLastVersionInHistory()
    {
        await using var dbContext = new TemporalContext();
        var prod = new TemporalProduct() { Name = "To delete" };
        await dbContext.Products.AddAsync(prod);
        await dbContext.SaveChangesAsync();

        dbContext.Products.Remove(prod);
        await dbContext.SaveChangesAsync();

        Assert.False(await dbContext.Products.AnyAsync(p => p.Id == prod.Id));
        var deleted = await dbContext.Products
            .TemporalAll()
            .AsNoTracking()
            .SingleAsync(p => p.Id == prod.Id);
        Assert.Equal("To delete", deleted.Name);
    }

    [Fact]
    public async Task ChangesOutsideEfAreCaptured()
    {
        await using var dbContext = new TemporalContext();
        var prod = new TemporalProduct() { Name = "Old Name" };
        await dbContext.Products.AddAsync(prod);
        await dbContext.SaveChangesAsync();

        await dbContext.Database.ExecuteSqlAsync($"UPDATE Products SET Name = 'Raw SQL' WHERE Id = {prod.Id}");

        var names = await dbContext.Products
            .TemporalAll()
            .Where(p => p.Id == prod.Id)
            .OrderBy(p => EF.Property<DateTime>(p, "ValidFrom"))
            .Select(p => p.Name)
            .ToListAsync();

        Assert.Equal(["Old Name", "Raw SQL"], names);
    }
}
