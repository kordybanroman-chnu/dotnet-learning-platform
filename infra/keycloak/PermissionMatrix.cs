using Pulumi;
using Pulumi.Keycloak;
using Pulumi.Keycloak.OpenId;
using Pulumi.Keycloak.OpenId.Inputs;

public static class PermissionMatrix
{
    public static void Apply(
        RealmResources realm,
        ClientResources clients,
        CustomResourceOptions options)
    {
        var enrollments = CreateEnrollments(realm, clients.EnrollmentsApi, options);
        var catalog = CreateCatalog(realm, clients.CatalogApi, options);
        CreatePayments(realm, clients.PaymentsApi, options);

        _ = enrollments;
        _ = catalog;
    }

    private static object CreateEnrollments(
        RealmResources realm,
        Client server,
        CustomResourceOptions options)
    {
        var read = Scope("enrollments:read", server, realm, options);
        var create = Scope("enrollments:create", server, realm, options);
        var update = Scope("enrollments:update", server, realm, options);
        var delete = Scope("enrollments:delete", server, realm, options);
        var approve = Scope("enrollments:approve", server, realm, options);

        var resource = Resource(
            "enrollments-api",
            server,
            realm,
            ["/api/enrollments/*", "/api/students/*", "/api/courses/*"],
            [read, create, update, delete, approve],
            options);

        var adminPolicy = Policy("enrollments-admin", server, realm.Admin, realm, options);
        var managerPolicy = Policy("enrollments-manager", server, realm.Manager, realm, options);
        var userPolicy = Policy("enrollments-user", server, realm.User, realm, options);

        Permission("enrollments-admin", server, realm, resource, [read, create, update, delete, approve], adminPolicy, options);
        Permission("enrollments-manager", server, realm, resource, [read, update, approve], managerPolicy, options);
        Permission("enrollments-user", server, realm, resource, [read, create], userPolicy, options);

        return resource;
    }

    private static object CreateCatalog(
        RealmResources realm,
        Client server,
        CustomResourceOptions options)
    {
        var read = Scope("catalog:read", server, realm, options);
        var create = Scope("catalog:create", server, realm, options);
        var update = Scope("catalog:update", server, realm, options);
        var delete = Scope("catalog:delete", server, realm, options);
        var publish = Scope("catalog:publish", server, realm, options);

        var resource = Resource(
            "catalog-api",
            server,
            realm,
            ["/api/courses/*", "/api/categories/*"],
            [read, create, update, delete, publish],
            options);

        var adminPolicy = Policy("catalog-admin", server, realm.Admin, realm, options);
        var managerPolicy = Policy("catalog-manager", server, realm.Manager, realm, options);
        var userPolicy = Policy("catalog-user", server, realm.User, realm, options);
        var guestPolicy = Policy("catalog-guest", server, realm.Guest, realm, options);

        Permission("catalog-admin", server, realm, resource, [read, create, update, delete, publish], adminPolicy, options);
        Permission("catalog-manager", server, realm, resource, [read, update, publish], managerPolicy, options);
        Permission("catalog-user", server, realm, resource, [read], userPolicy, options);
        Permission("catalog-guest", server, realm, resource, [read], guestPolicy, options);

        return resource;
    }

    private static void CreatePayments(
        RealmResources realm,
        Client server,
        CustomResourceOptions options)
    {
        var read = Scope("payments:read", server, realm, options);
        var process = Scope("payments:process", server, realm, options);
        var refund = Scope("payments:refund", server, realm, options);

        var resource = Resource(
            "payments-api",
            server,
            realm,
            ["/api/payments/*"],
            [read, process, refund],
            options);

        var adminPolicy = Policy("payments-admin", server, realm.Admin, realm, options);
        Permission("payments-admin", server, realm, resource, [read, process, refund], adminPolicy, options);
    }

    private static ClientAuthorizationScope Scope(
        string name,
        Client server,
        RealmResources realm,
        CustomResourceOptions options) =>
        new($"scope-{name.Replace(':', '-')}", new ClientAuthorizationScopeArgs
        {
            RealmId = realm.Realm.Id,
            ResourceServerId = server.ResourceServerId,
            Name = name,
            DisplayName = name
        }, options);

    private static ClientAuthorizationResource Resource(
        string name,
        Client server,
        RealmResources realm,
        string[] uris,
        ClientAuthorizationScope[] scopes,
        CustomResourceOptions options)
    {
        var args = new ClientAuthorizationResourceArgs
        {
            RealmId = realm.Realm.Id,
            ResourceServerId = server.ResourceServerId,
            Name = name,
            DisplayName = name,
            Type = "urn:platform:api"
        };

        foreach (var uri in uris)
            args.Uris.Add(uri);

        foreach (var scope in scopes)
            args.Scopes.Add(scope.Name);

        return new ClientAuthorizationResource($"resource-{name}", args, options);
    }

    private static ClientRolePolicy Policy(
        string name,
        Client server,
        Role role,
        RealmResources realm,
        CustomResourceOptions options) =>
        new($"policy-{name}", new ClientRolePolicyArgs
        {
            RealmId = realm.Realm.Id,
            ResourceServerId = server.ResourceServerId,
            Name = name,
            Description = $"Role policy {name}",
            Type = "role",
            DecisionStrategy = "UNANIMOUS",
            Logic = "POSITIVE",
            FetchRoles = true,
            Roles = { new ClientRolePolicyRoleArgs { Id = role.Id, Required = false } }
        }, options);

    private static ClientAuthorizationPermission Permission(
        string name,
        Client server,
        RealmResources realm,
        ClientAuthorizationResource resource,
        ClientAuthorizationScope[] scopes,
        ClientRolePolicy policy,
        CustomResourceOptions options)
    {
        var args = new ClientAuthorizationPermissionArgs
        {
            RealmId = realm.Realm.Id,
            ResourceServerId = server.ResourceServerId,
            Name = $"{name}-permission",
            Description = $"Permission {name}",
            Type = "scope",
            DecisionStrategy = "UNANIMOUS"
        };

        args.Resources.Add(resource.Id);
        args.Policies.Add(policy.Id);

        foreach (var scope in scopes)
            args.Scopes.Add(scope.Name);

        return new ClientAuthorizationPermission($"permission-{name}", args, options);
    }
}
