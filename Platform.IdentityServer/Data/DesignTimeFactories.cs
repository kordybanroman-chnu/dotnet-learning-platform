using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Platform.IdentityServer.Data;

public sealed class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(ConnectionString)
            .Options);

    private const string ConnectionString =
        "Server=localhost,1433;Database=IdentityServerDb;User Id=sa;Password=Pass@word1;TrustServerCertificate=True";
}

public sealed class ConfigurationDbContextFactory : IDesignTimeDbContextFactory<ConfigurationDbContext>
{
    public ConfigurationDbContext CreateDbContext(string[] args)
    {
        var context = new ConfigurationDbContext(new DbContextOptionsBuilder<ConfigurationDbContext>()
            .UseSqlServer(
                ConnectionString,
                sql => sql
                    .MigrationsAssembly(typeof(ConfigurationDbContextFactory).Assembly.FullName)
                    .MigrationsHistoryTable("__EFMigrationsHistory_Configuration"))
            .Options);

        context.StoreOptions = new ConfigurationStoreOptions();
        return context;
    }

    private const string ConnectionString =
        "Server=localhost,1433;Database=IdentityServerDb;User Id=sa;Password=Pass@word1;TrustServerCertificate=True";
}

public sealed class PersistedGrantDbContextFactory : IDesignTimeDbContextFactory<PersistedGrantDbContext>
{
    public PersistedGrantDbContext CreateDbContext(string[] args)
    {
        var context = new PersistedGrantDbContext(new DbContextOptionsBuilder<PersistedGrantDbContext>()
            .UseSqlServer(
                ConnectionString,
                sql => sql
                    .MigrationsAssembly(typeof(PersistedGrantDbContextFactory).Assembly.FullName)
                    .MigrationsHistoryTable("__EFMigrationsHistory_PersistedGrant"))
            .Options);

        context.StoreOptions = new OperationalStoreOptions();
        return context;
    }

    private const string ConnectionString =
        "Server=localhost,1433;Database=IdentityServerDb;User Id=sa;Password=Pass@word1;TrustServerCertificate=True";
}
