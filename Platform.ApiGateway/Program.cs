using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Platform.ServiceDefaults;
using Yarp.ReverseProxy.Model;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "platform-auth";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "platform-api";
var jwtSecret = builder.Configuration["Jwt:SecretKey"]
    ?? "platform-development-jwt-secret-key-0123456789abcdef";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseAuthentication();

app.Use(async (context, next) =>
{
    var path = context.Request.Path;

    if (RequiresAuth(path) && context.User.Identity?.IsAuthenticated != true)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "unauthorized" });
        return;
    }

    await next();
});

app.UseAuthorization();

app.Use(async (context, next) =>
{
    var stopwatch = Stopwatch.StartNew();
    try
    {
        await next();
    }
    finally
    {
        stopwatch.Stop();
        var route = context.Features.Get<IReverseProxyFeature>()?.Route.Config.RouteId ?? "-";
        app.Logger.LogInformation(
            "{Method} {Path} from {ClientIp} -> route {Route}: {StatusCode} in {ElapsedMilliseconds} ms",
            context.Request.Method, context.Request.Path, context.Connection.RemoteIpAddress,
            route, context.Response.StatusCode, stopwatch.ElapsedMilliseconds);
    }
});

app.MapReverseProxy();
app.MapDefaultEndpoints();

app.Run();

static bool RequiresAuth(PathString path) =>
    path.StartsWithSegments("/users") ||
    path.Equals("/auth/logout", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/auth/revoke-token", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/auth/change-password", StringComparison.OrdinalIgnoreCase);
