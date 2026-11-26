using Pulumi;
using Pulumi.Keycloak;

return await Deployment.RunAsync<PlatformKeycloakStack>();

public sealed class PlatformKeycloakStack : Stack
{
    public PlatformKeycloakStack()
    {
        var keycloakUrl = Environment.GetEnvironmentVariable("KEYCLOAK_URL") ?? "http://localhost:8080";
        var provider = new Provider("keycloak", new ProviderArgs
        {
            Url = keycloakUrl,
            ClientId = "admin-cli",
            Username = Environment.GetEnvironmentVariable("KEYCLOAK_ADMIN") ?? "admin",
            Password = Environment.GetEnvironmentVariable("KEYCLOAK_ADMIN_PASSWORD") ?? "admin123",
            Realm = "master",
            InitialLogin = true
        });

        var options = new CustomResourceOptions { Provider = provider };
        var realm = RealmProvisioning.Create(options);

        var clients = ClientFactory.Create(realm, options);
        PermissionMatrix.Apply(realm, clients, options);
        Users.Create(realm, clients, options);

        RealmUrl = Output.Format($"{keycloakUrl.TrimEnd('/')}/realms/{realm.Realm.RealmName}");
        AdminConsoleUrl = Output.Format($"{keycloakUrl.TrimEnd('/')}/admin/{realm.Realm.RealmName}/console");
        PostmanClientId = clients.Postman.ClientId;
        SwaggerClientId = clients.Swagger.ClientId;
        AggregatorClientId = clients.Aggregator.ClientId;
        PostmanClientSecret = Output.CreateSecret("postman_secret");
        AggregatorClientSecret = Output.CreateSecret("aggregator_secret");
    }

    [Output]
    public Output<string> RealmUrl { get; }

    [Output]
    public Output<string> AdminConsoleUrl { get; }

    [Output]
    public Output<string> PostmanClientId { get; }

    [Output]
    public Output<string> SwaggerClientId { get; }

    [Output]
    public Output<string> AggregatorClientId { get; }

    [Output]
    public Output<string> PostmanClientSecret { get; }

    [Output]
    public Output<string> AggregatorClientSecret { get; }
}
