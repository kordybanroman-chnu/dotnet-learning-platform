using Pulumi;
using Pulumi.Keycloak.OpenId;
using Pulumi.Keycloak.OpenId.Inputs;

public sealed record ClientResources(
    Client EnrollmentsApi,
    Client CatalogApi,
    Client PaymentsApi,
    Client Postman,
    Client Swagger,
    Client Aggregator);

public static class ClientFactory
{
    public static ClientResources Create(RealmResources realm, CustomResourceOptions options)
    {
        var enrollmentsApi = CreateResourceServer("enrollments-api", "Enrollments API", realm, options);
        var catalogApi = CreateResourceServer("catalog-api", "Catalog API", realm, options);
        var paymentsApi = CreateResourceServer("payments-api", "Payments API", realm, options);

        var postman = new Client("client-postman", new ClientArgs
        {
            RealmId = realm.Realm.Id,
            ClientId = "postman",
            Name = "Postman authorization code client",
            AccessType = "CONFIDENTIAL",
            StandardFlowEnabled = true,
            DirectAccessGrantsEnabled = true,
            ServiceAccountsEnabled = false,
            ClientSecret = "postman_secret",
            PkceCodeChallengeMethod = "S256",
            ValidRedirectUris = { "https://oauth.pstmn.io/v1/callback" },
            WebOrigins = { "+" },
            FullScopeAllowed = true
        }, options);

        var swagger = new Client("client-swagger", new ClientArgs
        {
            RealmId = realm.Realm.Id,
            ClientId = "swagger",
            Name = "Swagger public client",
            AccessType = "PUBLIC",
            StandardFlowEnabled = true,
            DirectAccessGrantsEnabled = false,
            ServiceAccountsEnabled = false,
            PkceCodeChallengeMethod = "S256",
            ValidRedirectUris =
            {
                "http://localhost:5001/swagger/oauth2-redirect.html",
                "http://localhost:5002/swagger/oauth2-redirect.html"
            },
            WebOrigins = { "+" }
        }, options);

        var aggregator = new Client("client-aggregator", new ClientArgs
        {
            RealmId = realm.Realm.Id,
            ClientId = "aggregator",
            Name = "Aggregator service account",
            AccessType = "CONFIDENTIAL",
            StandardFlowEnabled = false,
            DirectAccessGrantsEnabled = false,
            ServiceAccountsEnabled = true,
            ClientSecret = "aggregator_secret"
        }, options);

        AddAudience("postman", postman, "enrollments-api", enrollmentsApi, options);
        AddAudience("postman", postman, "catalog-api", catalogApi, options);
        AddAudience("postman", postman, "payments-api", paymentsApi, options);
        AddAudience("swagger", swagger, "enrollments-api", enrollmentsApi, options);
        AddAudience("swagger", swagger, "catalog-api", catalogApi, options);

        return new ClientResources(enrollmentsApi, catalogApi, paymentsApi, postman, swagger, aggregator);
    }

    private static Client CreateResourceServer(
        string clientId,
        string name,
        RealmResources realm,
        CustomResourceOptions options) =>
        new($"resource-server-{clientId}", new ClientArgs
        {
            RealmId = realm.Realm.Id,
            ClientId = clientId,
            Name = name,
            AccessType = "CONFIDENTIAL",
            StandardFlowEnabled = false,
            DirectAccessGrantsEnabled = false,
            ServiceAccountsEnabled = true,
            Authorization = new ClientAuthorizationArgs
            {
                PolicyEnforcementMode = "ENFORCING",
                DecisionStrategy = "AFFIRMATIVE",
                KeepDefaults = false
            }
        }, options);

    private static void AddAudience(
        string clientName,
        Client client,
        string resourceServerName,
        Client resourceServer,
        CustomResourceOptions options) =>
        _ = new AudienceProtocolMapper($"audience-{clientName}-{resourceServerName}", new AudienceProtocolMapperArgs
        {
            RealmId = client.RealmId,
            ClientId = client.Id,
            Name = $"audience-{resourceServerName}",
            IncludedClientAudience = resourceServer.ClientId,
            AddToAccessToken = true,
            AddToIdToken = false,
            AddToTokenIntrospection = true
        }, options);
}
