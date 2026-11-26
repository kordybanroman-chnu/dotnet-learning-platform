using Platform.IdentityServer;

var builder = WebApplication.CreateBuilder(args);
var app = builder
    .ConfigureServices()
    .ConfigurePipeline();

if (app.Configuration.GetValue("IdentityServer:MigrateAndSeed", true))
    await IdentityServerSeeder.SeedAsync(app.Services, app.Configuration);

app.Run();

public partial class Program;
