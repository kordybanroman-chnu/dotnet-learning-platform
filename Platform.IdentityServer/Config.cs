using Duende.IdentityServer.Models;

namespace Platform.IdentityServer;

public static class Config
{
    public const string EnrollmentsResource = "enrollments-api";
    public const string CatalogResource = "catalog-api";
    public const string PaymentsResource = "payments-api";
    public const string ReviewsResource = "reviews-api";

    public static IEnumerable<IdentityResource> IdentityResources =>
    [
        new IdentityResources.OpenId(),
        new IdentityResources.Profile(),
        new IdentityResources.Email()
    ];

    public static IEnumerable<ApiScope> ApiScopes =>
    [
        new("enrollments:read", "Read enrollments"),
        new("enrollments:create", "Create enrollments"),
        new("enrollments:update", "Update enrollments"),
        new("enrollments:delete", "Delete enrollments"),
        new("enrollments:approve", "Approve enrollments"),
        new("catalog:read", "Read catalog"),
        new("catalog:create", "Create catalog courses"),
        new("catalog:update", "Update catalog courses"),
        new("catalog:delete", "Delete catalog courses"),
        new("catalog:publish", "Publish catalog courses"),
        new("payments:read", "Read payments"),
        new("payments:process", "Process payments"),
        new("payments:refund", "Refund payments"),
        new("reviews:read", "Read reviews")
    ];

    public static IEnumerable<ApiResource> ApiResources =>
    [
        new(EnrollmentsResource, "Enrollments API")
        {
            Scopes =
            {
                "enrollments:read", "enrollments:create", "enrollments:update",
                "enrollments:delete", "enrollments:approve"
            }
        },
        new(CatalogResource, "Catalog API")
        {
            Scopes =
            {
                "catalog:read", "catalog:create", "catalog:update",
                "catalog:delete", "catalog:publish"
            }
        },
        new(PaymentsResource, "Payments API")
        {
            Scopes = { "payments:read", "payments:process", "payments:refund" }
        },
        new(ReviewsResource, "Reviews API")
        {
            Scopes = { "reviews:read" }
        }
    ];

    public static IEnumerable<Client> Clients =>
    [
        new()
        {
            ClientId = "postman",
            ClientName = "Postman authorization code client",
            AllowedGrantTypes = GrantTypes.Code,
            RequirePkce = true,
            ClientSecrets = { new Secret("postman_secret".Sha256()) },
            RedirectUris = { "https://oauth.pstmn.io/v1/callback" },
            AllowOfflineAccess = true,
            AllowedScopes =
            {
                "openid", "profile", "email", "offline_access",
                "enrollments:read", "enrollments:create", "enrollments:update",
                "enrollments:delete", "enrollments:approve",
                "catalog:read", "catalog:create", "catalog:update",
                "catalog:delete", "catalog:publish",
                "payments:read", "payments:process", "payments:refund",
                "reviews:read"
            }
        },
        new()
        {
            ClientId = "swagger",
            ClientName = "Swagger public client",
            AllowedGrantTypes = GrantTypes.Code,
            RequirePkce = true,
            RequireClientSecret = false,
            RedirectUris =
            {
                "http://localhost:5001/swagger/oauth2-redirect.html",
                "http://localhost:5002/swagger/oauth2-redirect.html"
            },
            AllowedScopes = { "openid", "profile", "email", "enrollments:read", "catalog:read" }
        },
        new()
        {
            ClientId = "aggregator_service",
            ClientName = "Aggregator service-to-service client",
            AllowedGrantTypes = GrantTypes.ClientCredentials,
            ClientSecrets = { new Secret("aggregator_secret".Sha256()) },
            AllowedScopes = { "enrollments:read", "catalog:read", "reviews:read" }
        }
    ];
}
