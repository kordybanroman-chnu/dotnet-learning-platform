using Pulumi;
using Pulumi.Keycloak;

public sealed record RealmResources(Realm Realm, Role Admin, Role Manager, Role User, Role Guest);

public static class RealmProvisioning
{
    public const string RealmName = "DevRealmDrivers";

    public static RealmResources Create(CustomResourceOptions options)
    {
        var realm = new Realm("platform-realm", new RealmArgs
        {
            RealmName = RealmName,
            Enabled = true,
            RegistrationAllowed = true,
            ResetPasswordAllowed = true,
            RememberMe = true,
            LoginTheme = "keycloak",
            EmailTheme = "keycloak",
            SslRequired = "none"
        }, options);

        var admin = new Role("role-admin", new RoleArgs
        {
            RealmId = realm.Id,
            Name = "admin",
            Description = "Platform administrator"
        }, options);

        var manager = new Role("role-manager", new RoleArgs
        {
            RealmId = realm.Id,
            Name = "manager",
            Description = "Catalog and enrollment manager"
        }, options);

        var user = new Role("role-user", new RoleArgs
        {
            RealmId = realm.Id,
            Name = "user",
            Description = "Authenticated platform user"
        }, options);

        var guest = new Role("role-guest", new RoleArgs
        {
            RealmId = realm.Id,
            Name = "guest",
            Description = "Read-only catalog visitor"
        }, options);

        return new RealmResources(realm, admin, manager, user, guest);
    }
}
