using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Mappers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Platform.IdentityServer.Data;
using Platform.IdentityServer.Models;

namespace Platform.IdentityServer;

public static class IdentityServerSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
    {
        await using var scope = services.CreateAsyncScope();
        var serviceProvider = scope.ServiceProvider;

        await serviceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        await serviceProvider.GetRequiredService<PersistedGrantDbContext>().Database.MigrateAsync();

        var configurationDbContext = serviceProvider.GetRequiredService<ConfigurationDbContext>();
        await configurationDbContext.Database.MigrateAsync();

        if (!await configurationDbContext.Clients.AnyAsync())
        {
            configurationDbContext.Clients.AddRange(Config.Clients.Select(client => client.ToEntity()));
            configurationDbContext.IdentityResources.AddRange(
                Config.IdentityResources.Select(resource => resource.ToEntity()));
            configurationDbContext.ApiScopes.AddRange(Config.ApiScopes.Select(scopeItem => scopeItem.ToEntity()));
            configurationDbContext.ApiResources.AddRange(
                Config.ApiResources.Select(resource => resource.ToEntity()));
            await configurationDbContext.SaveChangesAsync();
        }

        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var userName = configuration["Seed:AdminUserName"] ?? "admin";
        var admin = await userManager.FindByNameAsync(userName);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = userName,
                Email = configuration["Seed:AdminEmail"] ?? "admin@platform.local",
                FullName = "IdentityServer Administrator",
                EmailConfirmed = true
            };

            var password = configuration["Seed:AdminPassword"] ?? "Admin@12345";
            var result = await userManager.CreateAsync(admin, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Cannot seed IdentityServer user: {string.Join("; ", result.Errors.Select(x => x.Description))}");
            }
        }
    }
}
