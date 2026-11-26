using Platform.Authorization;
using Platform.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddPlatformAuthentication("payments-api");

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(PlatformPermissions.PaymentsRead, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.PaymentsRead)));
    options.AddPolicy(PlatformPermissions.PaymentsProcess, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.PaymentsProcess)));
    options.AddPolicy(PlatformPermissions.PaymentsRefund, policy =>
        policy.Requirements.Add(new PermissionRequirement(PlatformPermissions.PaymentsRefund)));
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
});

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapDefaultEndpoints();

app.Run();
