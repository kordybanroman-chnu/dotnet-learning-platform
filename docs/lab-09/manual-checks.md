# Лаб. 09: ручні сценарії

Команди наведені для запуску через `Platform.AppHost`. Gateway слухає `http://localhost:5000`, IdentityServer - `http://localhost:5005`, Keycloak - `http://localhost:8080`.

## 1. Запуск

```bash
dotnet user-secrets set "Parameters:jwt-secret" "platform-development-jwt-secret-key-0123456789abcdef" --project Platform.AppHost
dotnet user-secrets set "Parameters:keycloak-admin" "admin" --project Platform.AppHost
dotnet user-secrets set "Parameters:keycloak-admin-password" "admin123" --project Platform.AppHost
ASPIRE_CONTAINER_RUNTIME=podman dotnet run --project Platform.AppHost
```

У Dashboard мають бути `sql`, `IdentityDb`, `IdentityServerDb`, `mongo`, `redis`, `messaging`, `keycloak`, `auth-api`, `identityserver`, `enrollments-api`, `catalog-api`, `reviews-api`, `payments-api`, `aggregator`, `gateway`.

Окремий термінал для Keycloak:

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

Після `pulumi up`:

```bash
bash docs/lab-09/scripts/reset-demo-passwords.sh
```

## 2. Auth Service

Реєстрація:

```bash
curl -i -X POST http://localhost:5000/auth/register \
  -H 'Content-Type: application/json' \
  -d '{"userName":"student1","email":"student1@example.com","password":"Student@123","fullName":"Student One"}'
```

Очікування: 201. Login до підтвердження email:

```bash
curl -i -X POST http://localhost:5000/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"userName":"student1","password":"Student@123"}'
```

Очікування: 403 `Email is not confirmed`.

Підтвердження email: знайти в логах `auth-api` рядок `Confirmation email to student1@example.com. Link: ...`, взяти `email` і `token` з посилання, виконати:

```bash
curl -i -X POST http://localhost:5000/auth/verify-email \
  -H 'Content-Type: application/json' \
  -d '{"email":"student1@example.com","token":"<token>"}'
```

Очікування: 204. Після цього login повертає 200, access token у тілі, refresh token у cookie `refreshToken`.

Ротація:

```bash
curl -s -c cookies.txt -X POST http://localhost:5000/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"userName":"student1","password":"Student@123"}' > login.json

curl -i -b cookies.txt -c cookies.txt -X POST http://localhost:5000/auth/refresh-token
curl -i -b old-cookies.txt -X POST http://localhost:5000/auth/refresh-token
```

Другий запит зі старим cookie має повернути 401.

Ролі:

```bash
ADMIN_TOKEN=$(curl -s -X POST http://localhost:5000/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"userName":"admin","password":"Admin@12345"}' | jq -r .accessToken)

curl -i http://localhost:5000/users
curl -i http://localhost:5000/users -H "Authorization: Bearer $ADMIN_TOKEN"
```

Очікування: 401 без токена, 200 з токеном Admin.

## 3. IdentityServer

Discovery:

```bash
curl -s http://localhost:5005/.well-known/openid-configuration | jq '.issuer, .token_endpoint'
```

Очікування: `http://localhost:5005`, `http://localhost:5005/connect/token`.

Client Credentials:

```bash
curl -s -X POST http://localhost:5005/connect/token \
  -H 'Content-Type: application/x-www-form-urlencoded' \
  -d 'grant_type=client_credentials&client_id=aggregator_service&client_secret=aggregator_secret&scope=enrollments:read%20catalog:read%20reviews:read' \
  | jq -r .access_token
```

Декодований токен не містить `sub`, має `client_id=aggregator_service` і scopes.

Authorization Code Flow:

1. Відкрити `http://localhost:5005` і увійти `admin` / `Admin@12345`.
2. У Postman створити OAuth 2.0 Authorization Code запит:
   - Auth URL: `http://localhost:5005/connect/authorize`
   - Token URL: `http://localhost:5005/connect/token`
   - Client ID: `postman`
   - Client Secret: `postman_secret`
   - Callback: `https://oauth.pstmn.io/v1/callback`
   - Scopes: `openid profile email enrollments:read catalog:read`
   - PKCE: S256.
3. Після логіну Postman отримує access token з `sub`.

Негативна перевірка PKCE:

```bash
curl -i 'http://localhost:5005/connect/authorize?client_id=swagger&redirect_uri=http%3A%2F%2Flocalhost%3A5001%2Fswagger%2Foauth2-redirect.html&response_type=code&scope=openid&state=x'
```

Очікування: редірект на сторінку помилки IdentityServer, код не видається.

Aggregator:

```bash
curl -s 'http://localhost:5000/api/aggregator/enrollments/1/full' | jq '.enrollment.id, .courses[0].id'
```

Очікування: 200 і заповнені `enrollment` та `courses`; у логах `aggregator` є запит до `/connect/token`.

## 4. Keycloak

Перевірка realm:

```bash
curl -s http://localhost:8080/realms/DevRealmDrivers/.well-known/openid-configuration | jq '.issuer'
```

Очікування: `http://localhost:8080/realms/DevRealmDrivers`.

RPT для manager:

```bash
ACCESS=$(curl -s -X POST http://localhost:8080/realms/DevRealmDrivers/protocol/openid-connect/token \
  -H 'Content-Type: application/x-www-form-urlencoded' \
  -d 'grant_type=password&client_id=postman&client_secret=postman_secret&username=bob&password=Passw0rd!&scope=openid' \
  | jq -r .access_token)

RPT=$(curl -s -X POST http://localhost:8080/realms/DevRealmDrivers/protocol/openid-connect/token \
  -H "Authorization: Bearer $ACCESS" \
  -H 'Content-Type: application/x-www-form-urlencoded' \
  -d 'grant_type=urn:ietf:params:oauth:grant-type:uma-ticket&audience=enrollments-api' \
  | jq -r .access_token)
```

Декодувати RPT на jwt.io. У `authorization.permissions[0].scopes` мають бути `enrollments:read`, `enrollments:update`, `enrollments:approve`.

Матриця:

```bash
curl -i 'http://localhost:5000/api/enrollments?studentId=1' -H "Authorization: Bearer $RPT"
curl -i -X POST http://localhost:5000/api/enrollments/1/confirm -H "Authorization: Bearer $RPT"
curl -i -X POST http://localhost:5000/api/enrollments/1/cancel -H "Authorization: Bearer $RPT"
curl -i -X PUT http://localhost:5000/api/enrollments/1 \
  -H "Authorization: Bearer $RPT" -H 'Content-Type: application/json' \
  -d '{"note":"manager update","preferredSchedule":"Пн"}'
```

Очікування: 200, 204, 403, 204. DELETE `/api/enrollments/{id}` для manager повертає 403; для admin 204.

Catalog для manager:

```bash
CATALOG_RPT=$(curl -s -X POST http://localhost:8080/realms/DevRealmDrivers/protocol/openid-connect/token \
  -H "Authorization: Bearer $ACCESS" \
  -H 'Content-Type: application/x-www-form-urlencoded' \
  -d 'grant_type=urn:ietf:params:oauth:grant-type:uma-ticket&audience=catalog-api' \
  | jq -r .access_token)

curl -i -X PUT http://localhost:5000/api/courses/101/price \
  -H "Authorization: Bearer $CATALOG_RPT" \
  -H 'Content-Type: application/json' -d '{"price":1500}'

curl -i -X DELETE http://localhost:5000/api/courses/101 -H "Authorization: Bearer $CATALOG_RPT"
```

Очікування: 204 і 403.

Payments:

```bash
ALICE_ACCESS=$(curl -s -X POST http://localhost:8080/realms/DevRealmDrivers/protocol/openid-connect/token \
  -H 'Content-Type: application/x-www-form-urlencoded' \
  -d 'grant_type=password&client_id=postman&client_secret=postman_secret&username=alice&password=Passw0rd!&scope=openid' \
  | jq -r .access_token)

ALICE_RPT=$(curl -s -X POST http://localhost:8080/realms/DevRealmDrivers/protocol/openid-connect/token \
  -H "Authorization: Bearer $ALICE_ACCESS" \
  -H 'Content-Type: application/x-www-form-urlencoded' \
  -d 'grant_type=urn:ietf:params:oauth:grant-type:uma-ticket&audience=payments-api' \
  | jq -r .access_token)

curl -i http://localhost:5000/api/payments -H "Authorization: Bearer $ALICE_RPT"
curl -i http://localhost:5000/api/payments -H "Authorization: Bearer $ACCESS"
```

Очікування: 200 для admin, 403 для manager.

Повна таблиця:

```bash
bash docs/lab-09/scripts/matrix.sh | tee docs/lab-09/matrix.md
```

## 5. Негативні перевірки

- Без токена `GET /api/courses` через Gateway повертає 401.
- Malformed JWT повертає 401, не 500.
- RPT без потрібного scope повертає 403.
- `pulumi preview` після `pulumi up` не показує змін.
- `dotnet test` не має падінь.

## 6. Знімки та докази

- `docs/lab-09/pulumi-preview.txt`: вивід `pulumi preview`.
- `docs/lab-09/jwt-auth.txt`: декодований Auth JWT.
- `docs/lab-09/jwt-identityserver.txt`: декодований Client Credentials токен без `sub`.
- `docs/lab-09/jwt-keycloak-manager.txt`: декодований RPT з `authorization.permissions`.
- `docs/lab-09/matrix.md`: фактичні коди.
- `docs/lab-09/postman/Platform.postman_collection.json`: колекція запитів.
