using Catalog.Api;
using Catalog.Api.Grpc;
using Catalog.Api.HealthChecks;
using Catalog.Api.Metrics;
using Catalog.Bll;
using Catalog.Bll.Caching;
using Catalog.Bll.Validators;
using Catalog.Dal;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Platform.Authorization;
using Platform.EventBus;
using Platform.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddEventBus();
builder.AddPlatformAuthentication("catalog-api");
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(PlatformPermissions.CatalogRead, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.CatalogRead)));
    options.AddPolicy(PlatformPermissions.CatalogCreate, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.CatalogCreate)));
    options.AddPolicy(PlatformPermissions.CatalogUpdate, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.CatalogUpdate)));
    options.AddPolicy(PlatformPermissions.CatalogDelete, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.CatalogDelete)));
    options.AddPolicy(PlatformPermissions.CatalogPublish, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.CatalogPublish)));
});
builder.AddRedisDistributedCache("redis", settings => settings.DisableHealthChecks = true);
builder.Services.AddMemoryCache(options => options.SizeLimit = 10_000);
builder.Services.AddSingleton<CacheMetrics>();
builder.Services.AddScoped<ICatalogCache, TwoLevelCache>();
builder.Services.AddGrpc(options => options.Interceptors.Add<GrpcLoggingInterceptor>());

var connectionString = builder.Configuration.GetConnectionString("CatalogDb")
    ?? throw new InvalidOperationException("Connection string 'CatalogDb' is missing");
var redisConnectionString = builder.Configuration.GetConnectionString("redis")
    ?? throw new InvalidOperationException("Connection string 'redis' is missing");

builder.Services.AddHealthChecks()
    .AddCatalogHealthChecks(connectionString, redisConnectionString);
builder.Services.AddGrpcHealthChecks(options =>
    options.Services.Map("", registration =>
        registration.Tags.Contains("ready") && !registration.Tags.Contains("cache")));

builder.Services.AddDbContext<CatalogDbContext>(options =>
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddSingleton<CatalogMetrics>();
builder.Services.AddHostedService<CatalogMetricsPoller>();
builder.Services.AddAutoMapper(configuration =>
{
    var licenseKey = builder.Configuration["AutoMapper:LicenseKey"];
    if (!string.IsNullOrWhiteSpace(licenseKey))
        configuration.LicenseKey = licenseKey;
    configuration.AddProfile<CourseProfile>();
});
builder.Services.AddValidatorsFromAssemblyContaining<CreateCourseDtoValidator>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        var environment = context.HttpContext.RequestServices.GetRequiredService<IHostEnvironment>();
        if (environment.IsDevelopment() && context.Exception is not null)
            context.ProblemDetails.Extensions["exception"] = context.Exception.Message;
    };
});
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

var app = builder.Build();

if (app.Configuration.GetValue("Catalog:MigrateAndSeed", true) && !app.Environment.IsProduction())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    await db.Database.MigrateAsync();
    await DbInitializer.SeedAsync(db);
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGrpcService<CatalogGrpcService>();
app.MapGrpcHealthChecksService();
app.MapDefaultEndpoints();

app.Run();
