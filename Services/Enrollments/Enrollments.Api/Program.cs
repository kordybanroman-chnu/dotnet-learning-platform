using Enrollments.Api;
using Enrollments.Api.Grpc;
using Enrollments.Api.HealthChecks;
using Enrollments.Api.IntegrationEvents;
using Enrollments.Api.Metrics;
using Enrollments.Bll;
using Enrollments.Dal;
using Platform.Authorization;
using Platform.EventBus;
using Platform.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddEventBus();
builder.AddPlatformAuthentication("enrollments-api");
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(PlatformPermissions.EnrollmentsRead, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.EnrollmentsRead)));
    options.AddPolicy(PlatformPermissions.EnrollmentsCreate, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.EnrollmentsCreate)));
    options.AddPolicy(PlatformPermissions.EnrollmentsUpdate, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.EnrollmentsUpdate)));
    options.AddPolicy(PlatformPermissions.EnrollmentsApprove, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.EnrollmentsApprove)));
    options.AddPolicy(PlatformPermissions.EnrollmentsDelete, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.EnrollmentsDelete)));
});
builder.Services.AddGrpc(options => options.Interceptors.Add<GrpcLoggingInterceptor>());

var connectionString = builder.Configuration.GetConnectionString("EnrollmentsDb")
    ?? throw new InvalidOperationException("Connection string 'EnrollmentsDb' is missing");

builder.Services.AddHealthChecks()
    .AddEnrollmentsHealthChecks(connectionString);
builder.Services.AddGrpcHealthChecks(options =>
    options.Services.Map("", registration =>
        registration.Tags.Contains("ready") && !registration.Tags.Contains("cache")));

builder.Services.AddScoped<IUnitOfWork>(_ => new UnitOfWork(connectionString));
builder.Services.AddScoped<IEnrollmentService, EnrollmentService>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<CourseCreatedHandler>();
builder.Services.AddScoped<CoursePriceChangedHandler>();
builder.Services.AddScoped<CourseRenamedHandler>();
builder.Services.AddScoped<CourseDeletedHandler>();
builder.Services.AddHostedService<CatalogEventsConsumer>();
builder.Services.AddSingleton<EnrollmentMetrics>();
builder.Services.AddHostedService<EnrollmentMetricsPoller>();
builder.Services.AddAutoMapper(cfg =>
{
    var licenseKey = builder.Configuration["AutoMapper:LicenseKey"];
    if (!string.IsNullOrWhiteSpace(licenseKey))
        cfg.LicenseKey = licenseKey;
    cfg.AddProfile<EnrollmentProfile>();
});
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails(o =>
    o.CustomizeProblemDetails = ctx =>
        ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGrpcService<EnrollmentsGrpcService>();
app.MapGrpcHealthChecksService();
app.MapDefaultEndpoints();

app.Run();
