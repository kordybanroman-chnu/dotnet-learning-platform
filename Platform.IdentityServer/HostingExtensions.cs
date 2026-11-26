using Duende.IdentityServer.EntityFramework.DbContexts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Platform.IdentityServer.Data;
using Platform.IdentityServer.Models;
using Platform.ServiceDefaults;

namespace Platform.IdentityServer;

internal static class HostingExtensions
{
    public static WebApplication ConfigureServices(this WebApplicationBuilder builder)
    {
        builder.AddServiceDefaults();

        var connectionString = builder.Configuration.GetConnectionString("IdentityServerDb")
            ?? throw new InvalidOperationException("Connection string 'IdentityServerDb' is missing");

        builder.Services.AddRazorPages();

        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

        builder.Services
            .AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequiredLength = 8;
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        builder.Services
            .AddIdentityServer(options =>
            {
                options.IssuerUri = builder.Configuration["IdentityServer:IssuerUri"] ?? "http://localhost:5005";
                options.EmitStaticAudienceClaim = true;
                options.Events.RaiseErrorEvents = true;
                options.Events.RaiseInformationEvents = true;
                options.Events.RaiseFailureEvents = true;
                options.Events.RaiseSuccessEvents = true;
            })
            .AddAspNetIdentity<ApplicationUser>()
            .AddConfigurationStore(options =>
            {
                options.ConfigureDbContext = context => context.UseSqlServer(
                    connectionString,
                    sql => sql
                        .MigrationsAssembly(typeof(HostingExtensions).Assembly.FullName)
                        .MigrationsHistoryTable("__EFMigrationsHistory_Configuration"));
            })
            .AddOperationalStore(options =>
            {
                options.ConfigureDbContext = context => context.UseSqlServer(
                    connectionString,
                    sql => sql
                        .MigrationsAssembly(typeof(HostingExtensions).Assembly.FullName)
                        .MigrationsHistoryTable("__EFMigrationsHistory_PersistedGrant"));
            });

        builder.Services.AddHealthChecks()
            .AddSqlServer(
                connectionString,
                name: "identityserver-db",
                failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy,
                tags: ["ready"],
                timeout: TimeSpan.FromSeconds(5));

        return builder.Build();
    }

    public static WebApplication ConfigurePipeline(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseStaticFiles();
        app.UseRouting();
        app.UseIdentityServer();
        app.UseAuthorization();

        app.MapRazorPages().RequireAuthorization();
        app.MapDefaultEndpoints();

        return app;
    }
}
