using Pulumi;
using Pulumi.Keycloak;
using Pulumi.Keycloak.Inputs;

public static class Users
{
    public static void Create(RealmResources realm, ClientResources clients, CustomResourceOptions options)
    {
        var alice = CreateUser("alice", "Alice", "Admin", "alice@example.com", realm, options);
        var bob = CreateUser("bob", "Bob", "Manager", "bob@example.com", realm, options);
        var carol = CreateUser("carol", "Carol", "User", "carol@example.com", realm, options);
        var dave = CreateUser("dave", "Dave", "Guest", "dave@example.com", realm, options);

        Assign("alice", alice, realm.Admin, realm, options);
        Assign("bob", bob, realm.Manager, realm, options);
        Assign("carol", carol, realm.User, realm, options);
        Assign("dave", dave, realm.Guest, realm, options);

        var serviceRole = new Role("aggregator-service-role", new RoleArgs
        {
            RealmId = realm.Realm.Id,
            ClientId = clients.Aggregator.Id,
            Name = "service",
            Description = "Aggregator service account role"
        }, options);
    }

    private static User CreateUser(
        string userName,
        string firstName,
        string lastName,
        string email,
        RealmResources realm,
        CustomResourceOptions options) =>
        new($"user-{userName}", new UserArgs
        {
            RealmId = realm.Realm.Id,
            Username = userName,
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            Enabled = true,
            EmailVerified = true,
            InitialPassword = new UserInitialPasswordArgs
            {
                Value = "Passw0rd!",
                Temporary = true
            }
        }, options);

    private static void Assign(
        string userName,
        User user,
        Role role,
        RealmResources realm,
        CustomResourceOptions options) =>
        _ = new UserRoles($"user-roles-{userName}", new UserRolesArgs
        {
            RealmId = realm.Realm.Id,
            UserId = user.Id,
            RoleIds = { role.Id }
        }, options);
}
