# Лаб. 09: карта критеріїв і доказів

Цей документ фіксує, де в репозиторії реалізований кожен критерій Лаб. 09 і чим його підтвердити. Шляхи вказані від кореня репозиторію. У методичці сервіс Orders відповідає Enrollments, Products відповідає Catalog; Payments створений спеціально для матриці платежів.

## Швидка перевірка

```bash
dotnet build Platform.slnx --nologo
dotnet test Platform.slnx --nologo
```

Очікування: 0 помилок, тести `Platform.Authorization.Tests`, `Auth.Api.Tests`, `Reviews.Domain.Tests`, `Platform.EventBus.Tests` проходять. NuGet audit може друкувати попередження про AutoMapper 16.2.0 і Aspire 9.5.2, вони не пов'язані з кодом Лаб. 09.

Запуск:

```bash
dotnet user-secrets set "Parameters:jwt-secret" "platform-development-jwt-secret-key-0123456789abcdef" --project Platform.AppHost
dotnet user-secrets set "Parameters:keycloak-admin" "admin" --project Platform.AppHost
dotnet user-secrets set "Parameters:keycloak-admin-password" "admin123" --project Platform.AppHost
ASPIRE_CONTAINER_RUNTIME=podman dotnet run --project Platform.AppHost
```

Keycloak піднімається в AppHost, Pulumi запускається окремо:

```bash
cd infra/keycloak
export PATH="$HOME/.pulumi/bin:$PATH"
export PULUMI_CONFIG_PASSPHRASE=lab09pass
export KEYCLOAK_URL=http://localhost:8080
export KEYCLOAK_ADMIN=admin
export KEYCLOAK_ADMIN_PASSWORD=admin123
pulumi login --local
pulumi stack init dev
pulumi preview
pulumi up
```

## Критерії

### 1. Auth Service на ASP.NET Identity з окремою базою через Aspire

Де:

- `Platform.AppHost/Program.cs`: `identityDb = sql.AddDatabase("IdentityDb")`, `auth-api` отримує `WithReference(identityDb)`.
- `Services/Auth/Auth.Api/Data/ApplicationUser.cs`: `ApplicationUser : IdentityUser`.
- `Services/Auth/Auth.Api/Data/ApplicationDbContext.cs`: `IdentityDbContext<ApplicationUser>`, `RefreshTokens`.
- `Services/Auth/Auth.Api/Program.cs`: `AddIdentity<ApplicationUser, IdentityRole>` з `RequiredLength = 8`, `MaxFailedAccessAttempts = 5`; `AddDbContext` з `UseSqlServer`.
- `Services/Auth/Auth.Api/Data/Migrations/`: міграція `InitialIdentity` з `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `RefreshTokens`.

Перевірка: у SQL Server є база `IdentityDb`; `SELECT COUNT(*) FROM AspNetRoles` повертає 2.

### 2. JWT: access 15 хв, refresh 7 днів, ротація

Де:

- `Services/Auth/Auth.Api/Services/JwtTokenService.cs`: `GenerateAccessToken`, `GenerateRefreshToken`, `ValidateToken`; claims `sub`, `unique_name`, `email`, `role`; `AccessTokenMinutes`.
- `Services/Auth/Auth.Api/Services/RefreshTokenService.cs`: SHA-256 хеш refresh-токена, `ExpiresAt`, `RevokedAt`, `ReplacedByTokenHash`; `RotateAsync` відкликає старий і створює новий; повторне використання відкликає всі токени.
- `Services/Auth/Auth.Api/Controllers/AuthController.cs`: `SetRefreshCookie` ставить `HttpOnly`, `SameSite=Strict`, `Path=/auth`.
- `Services/Auth/Auth.Api.Tests/JwtTokenServiceTests.cs`, `RefreshTokenServiceTests.cs`.

Перевірка: декодований access token має `exp - iat = 900`; після `POST /auth/refresh-token` старий refresh відхиляється.

### 3. Ендпоінти register / login / refresh-token / revoke-token / logout

Де: `Services/Auth/Auth.Api/Controllers/AuthController.cs`.

Перевірка:

```bash
curl -i -X POST http://localhost:5000/auth/register \
  -H 'Content-Type: application/json' \
  -d '{"userName":"student1","email":"student1@example.com","password":"Student@123"}'

curl -i -c cookies.txt -X POST http://localhost:5000/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"userName":"student1","password":"Student@123"}'

curl -i -b cookies.txt -X POST http://localhost:5000/auth/refresh-token
curl -i -b cookies.txt -X POST http://localhost:5000/auth/logout \
  -H "Authorization: Bearer <access-token>"
```

Пароль адміністратора: `admin` / `Admin@12345`.

### 4. Підтвердження email, відновлення та зміна пароля

Де: `AuthController.VerifyEmail`, `ResendVerification`, `ForgotPassword`, `ResetPassword`, `ChangePassword`; `LoggingEmailSender` пише посилання в лог.

Перевірка: після реєстрації login повертає 403 `Email is not confirmed`; токен з логу `Confirmation email to ... Link: ...` підтверджує email; `forgot-password` і `reset-password` змінюють пароль; після reset старі refresh-токени відкликані.

### 5. Ролі User / Admin і захищені /users

Де: `Services/Auth/Auth.Api/DbInitializer.cs` створює ролі та admin; `Controllers/UsersController.cs` має `[Authorize(Roles = "Admin")]` на списку, видаленні та призначенні ролей; owner-перевірка в `IsOwnerOrAdmin`.

Перевірка: `GET /users` без токена повертає 401, з токеном User повертає 403, з токеном Admin повертає 200.

### 6. Gateway маршрутизує /auth і /users, мікросервіси валідують JWT

Де:

- `Platform.ApiGateway/Program.cs`: `AddJwtBearer`, middleware `RequiresAuth` для `/users`, `/auth/logout`, `/auth/revoke-token`, `/auth/change-password`.
- `Platform.ApiGateway/appsettings.json`: маршрути `auth`, `users`, `payments`; кластери `auth`, `payments`.
- `Platform.AppHost/Program.cs`: `gateway` отримує `WithReference(auth)` і `WithReference(payments)`.
- `Services/*/*/Program.cs`: `builder.AddPlatformAuthentication(...)`, `app.UseAuthentication()`, `app.UseAuthorization()`.
- `Platform.Authorization/PlatformAuthenticationExtensions.cs`: три JWT-схеми та policy scheme.
- Атрибути `[Authorize]` у контролерах Enrollments, Catalog, Reviews, Payments.
- `Services/Enrollments/Enrollments.Api/Controllers/EnrollmentsController.cs`, `GetMine`: бере `email` з токена, знаходить студента і повертає лише його записи. Це використання claims у бізнес-логіці.

Перевірка: `curl -i http://localhost:5000/users` повертає 401; з токеном User на admin-endpoint повертає 403.

### 7. IdentityServer з окремою базою, ASP.NET Identity і EF-сховищами

Де:

- `Platform.AppHost/Program.cs`: `identityServerDb = sql.AddDatabase("IdentityServerDb")`, проєкт `identityserver` на порту 5005.
- `Platform.IdentityServer/HostingExtensions.cs`: `AddIdentityServer().AddAspNetIdentity<ApplicationUser>().AddConfigurationStore(...).AddOperationalStore(...)`.
- `Platform.IdentityServer/Data/ApplicationDbContext.cs`, `Data/DesignTimeFactories.cs`.
- `Platform.IdentityServer/Data/Migrations/Application`, `Configuration`, `PersistedGrant`.
- `Platform.IdentityServer/Pages/`: Quickstart UI, `Account/Login`, `Consent`, `Logout`, `Grants`, `Device`.

Перевірка: `http://localhost:5005/.well-known/openid-configuration` повертає issuer `http://localhost:5005`; у `IdentityServerDb` є таблиці `Clients`, `ApiResources`, `ApiScopes`, `PersistedGrants`. `IdentityDb` і `IdentityServerDb` живуть на одному контейнері SQL Server, але це різні бази; окремий контейнер не доданий, щоб не витрачати ще 2 ГБ RAM.

### 8. ApiResources, ApiScopes і три clients

Де: `Platform.IdentityServer/Config.cs`.

- Resources: `enrollments-api`, `catalog-api`, `payments-api`, `reviews-api`.
- Scopes: `enrollments:*`, `catalog:*`, `payments:*`, `reviews:read`.
- Clients: `postman` (Authorization Code + secret), `swagger` (public + PKCE S256), `aggregator_service` (Client Credentials).

Перевірка: `POST /connect/token` з `grant_type=client_credentials` повертає токен без `sub`; Authorization Code через Postman повертає токен з `sub`.

### 9. Мікросервіси приймають токени IdentityServer, Aggregator отримує Client Credentials

Де:

- `Platform.Authorization/PlatformAuthenticationExtensions.cs`: `AddJwtBearer("IdentityServer", Authority = http://localhost:5005, Audience = <service>-api)`.
- `Platform.Authorization/PermissionAuthorizationHandler.cs`: читає `scope` claim.
- `Services/*/*/Program.cs`: політики `options.AddPolicy("catalog:read", ...)` тощо.
- Контролери мають явний `[Authorize(Policy = "...")]` поруч із `[RequirePermission]`; Reviews використовує політику `reviews:read` у `Reviews.WebApi/Program.cs` і `[Authorize(Policy = "reviews:read")]`.
- `Platform.Aggregator/Services/IdentityServerTokenProvider.cs`: discovery, client credentials, кеш токена.
- `Platform.Aggregator/Services/BearerTokenHandler.cs`: додає `Authorization` до gRPC-викликів.
- `Platform.Aggregator/Program.cs`: `.AddHttpMessageHandler<BearerTokenHandler>()`.

Перевірка: Client Credentials токен має scopes `enrollments:read catalog:read reviews:read`; `GET /api/courses` з ним повертає 200, `DELETE /api/courses/101` повертає 403.

### 10. Keycloak через Aspire

Де: `Platform.AppHost/Program.cs`: `AddKeycloak("keycloak", 8080, keycloakAdmin, keycloakPassword).WithDataVolume().WithImageTag("26.3")`; Enrollments, Catalog, Payments отримують `WithReference(keycloak)`.

Перевірка: `http://localhost:8080` відкриває Admin Console, `GET http://localhost:8080/realms/DevRealmDrivers/.well-known/openid-configuration` повертає issuer realm.

### 11. Pulumi: realm, resource servers, scopes і ролі

Де:

- `infra/keycloak/RealmProvisioning.cs`: realm `DevRealmDrivers`, ролі `admin`, `manager`, `user`, `guest`.
- `infra/keycloak/ClientFactory.cs`: resource servers `enrollments-api`, `catalog-api`, `payments-api`.
- `infra/keycloak/PermissionMatrix.cs`: scopes, resources, role policies, scope permissions.
- `infra/keycloak/Pulumi.yaml`, `Program.cs`, `Keycloak.csproj`.

Перевірка: `pulumi preview` показує 59 ресурсів; manager RPT для `enrollments-api` містить `enrollments:read`, `enrollments:update`, `enrollments:approve`; payments має permission лише для admin.

Keycloak додає `authorization.permissions` у RPT, який видається для конкретного `audience` (resource server). Тому Postman і `matrix.sh` отримують окремий RPT для `enrollments-api`, `catalog-api` і `payments-api`. Це стандартна модель Keycloak Authorization Services, а не один токен на всі сервіси.

### 12. Clients і test users через Pulumi

Де: `infra/keycloak/ClientFactory.cs`: `postman`, `swagger`, `aggregator`, audience mappers; `infra/keycloak/Users.cs`: `alice`, `bob`, `carol`, `dave`, `InitialPassword { Temporary = true }`, `UserRoles`; client role `service` на клієнті Aggregator.

Перевірка: `pulumi stack output --show-secrets` повертає `RealmUrl`, `AdminConsoleUrl`, `PostmanClientId`, `SwaggerClientId`, `AggregatorClientId`, secrets; в Admin Console є 4 users і 4 realm roles.

Keycloak не має вбудованого Protocol Mapper для `authorization.permissions`. Цей claim формує Authorization Services у RPT, а не protocol mapper. Hardcoded-claim mapper тут був би неправильним: він записав би статичне значення замість реальних permissions. Доказ: `docs/lab-09/jwt-keycloak-manager.txt` містить `authorization.permissions` з `enrollments:read`, `enrollments:update`, `enrollments:approve`.

### 13. Permission-based авторизація [RequirePermission] на кожному ендпоінті

Де:

- `Platform.Authorization/PermissionRequirement.cs`, `PermissionAuthorizationHandler.cs`, `RequirePermissionAttribute.cs`.
- `Services/Enrollments/Enrollments.Api/Controllers/*.cs`: атрибут на кожній дії.
- `Services/Catalog/Catalog.Api/Controllers/*.cs`: атрибут на кожній дії, зокрема новий `POST /api/courses/{id}/publish`.
- `Services/Payments/Payments.Api/Controllers/PaymentsController.cs`: три дії.
- `Platform.Authorization.Tests/PermissionAuthorizationHandlerTests.cs`: 10 тестів, зокрема malformed JSON не кидає 500.

Перевірка: manager отримує 204 на `PUT /api/enrollments/1` і 403 на `DELETE /api/enrollments/{id}`, а також 204 на `PUT /api/courses/101/price` і 403 на `DELETE /api/courses/101`; user отримує 403 на будь-який payments-endpoint; guest отримує 200 на `GET /api/courses` і 403 на `GET /api/enrollments`.

## Матриця ролей

| Endpoint | admin | manager | user | guest |
| --- | --- | --- | --- | --- |
| GET `/api/enrollments` | 200 | 200 | 200 | 403 |
| POST `/api/enrollments` | 201 | 403 | 201 | 403 |
| POST `/api/enrollments/{id}/confirm` | 204 | 204 | 403 | 403 |
| POST `/api/enrollments/{id}/cancel` | 204 | 403 | 403 | 403 |
| PUT `/api/enrollments/{id}` | 204 | 204 | 403 | 403 |
| DELETE `/api/enrollments/{id}` | 204 | 403 | 403 | 403 |
| GET `/api/courses` | 200 | 200 | 200 | 200 |
| POST `/api/courses` | 201 | 403 | 403 | 403 |
| PUT `/api/courses/{id}/price` | 204 | 204 | 403 | 403 |
| DELETE `/api/courses/{id}` | 404 | 403 | 403 | 403 |
| POST `/api/courses/{id}/publish` | 204 | 204 | 403 | 403 |
| GET `/api/payments` | 200 | 403 | 403 | 403 |
| POST `/api/payments/process` | 201 | 403 | 403 | 403 |
| POST `/api/payments/refund` | 404 | 403 | 403 | 403 |

`DELETE /api/courses/{id}` і `POST /api/payments/refund` використовують неіснуючий id, тому admin отримує 404 після успішної перевірки permission. Це показує, що 403 не виникає через збій авторизації.

## Документи

- `docs/lab-09/manual-checks.md`: покрокові сценарії.
- `docs/lab-09/matrix.md`: фактичні коди після прогону.
- `docs/lab-09/postman/Platform.postman_collection.json`: колекція запитів.
- `docs/lab-09/scripts/reset-demo-passwords.sh`: постійні паролі для матриці.
- `docs/lab-09/scripts/matrix.sh`: генерація таблиці кодів.
