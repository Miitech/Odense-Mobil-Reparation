using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Repair.Persistence.Services;

namespace Repair.Persistence;

public sealed class RepairDbDesignTimeContextFactory : IDesignTimeDbContextFactory<RepairDatabaseContext>
{
    public RepairDatabaseContext CreateDbContext(string[] args)
    {
        var configurationService = new DatabaseConfigurationService();

        var optionsBuilder = new DbContextOptionsBuilder<RepairDatabaseContext>();

        configurationService.ConfigureDatabaseOptions(optionsBuilder);

        return new RepairDatabaseContext(optionsBuilder.Options);
    }
}
