# Лаб. 10: карта критеріїв і доказів

Цей документ фіксує, де в репозиторії реалізований кожен критерій Лаб. 10 і чим його підтвердити. Шляхи вказані від кореня репозиторію.

У методичці сервіс Orders відповідає Enrollments, Products відповідає Catalog. Запит `/api/products` з методички в цьому домені має шлях `/api/courses`. Після Лаб. 09 він вимагає Bearer-токен, тому без токена повертає 401.

Репозиторій на .NET 9, тому образи зібрані на `sdk:9.0` і `aspnet:9.0`, а не на 8.0 з прикладу методички. Замість Docker Desktop використано kind на rootless Podman.

## Швидка перевірка

```bash
dotnet build Platform.slnx --nologo
dotnet test Platform.slnx --nologo
kubectl get nodes
kubectl get pods,services
```

Очікування: збірка без помилок, тести проходять, вузол `Ready`, усі робочі навантаження платформи `Running`. Job `mongo-init` може показувати `Completed` до видалення за TTL; це нормально.

## 1. Aspir8 (aspirate) (1.2 б.)

Де:

- `Platform.AppHost/aspirate.json`: налаштування aspirate, тег `v1`, реєстр `localhost:5001`, builder `podman`.
- `Platform.AppHost/aspirate-output/`: маніфести для `sql`, `mongo`, `mongo-init`, `redis`, `messaging`, `keycloak`, `auth-api`, `identityserver`, `enrollments-api`, `catalog-api`, `reviews-api`, `payments-api`, `aggregator`, `gateway`.
- `Platform.AppHost/aspirate-output/*/deployment.yaml` або `statefulset.yaml`: робочі навантаження.
- `Platform.AppHost/aspirate-output/*/service.yaml`: ClusterIP-сервіси.
- `Platform.AppHost/aspirate-output/*/configmap.yaml`: явні ConfigMaps з відкритими налаштуваннями.
- `Platform.AppHost/aspirate-output/*/deployment.yaml` і `statefulset.yaml`: `secretRef` на Secrets.
- `Platform.AppHost/aspirate-output/mongo-init/job.yaml`: одноразова ініціалізація replica set `rs0`.
- `Platform.AppHost/aspirate-output/README.md`: список потрібних Secrets, образів і правок для Kubernetes.

Перевірка:

```bash
find Platform.AppHost/aspirate-output -name 'deployment.yaml' -o -name 'statefulset.yaml' -o -name 'service.yaml'
grep -RniE 'Pass@word1|platform-development-jwt-secret-key|Passw0rd1|admin123|eBggSYt8' Platform.AppHost/aspirate-output
kubectl apply -k Platform.AppHost/aspirate-output
```

Очікування: пошук секретів нічого не знаходить, apply створює ConfigMaps, Services, Deployments і StatefulSets. Secrets створюються окремо командами `kubectl create secret` з `Platform.AppHost/aspirate-output/README.md`. Для повного прогону створюються `CatalogDb` з `db/p2` і `EnrollmentsDb` з `db/p1`; `IdentityDb` та `IdentityServerDb` мігрують самі під час старту Auth API та IdentityServer.

Правки після генерації: секрети винесені з ConfigMap, `mongo-init` став Job, Mongo отримав коректний block scalar і адресу `mongo:27017`, Keycloak запускається з `--http-enabled=true`, `IdentityServer__Authority` вказує на `identityserver:5005`. Ці правки описані в `Platform.AppHost/aspirate-output/README.md`.

## 2. Багатоетапні Dockerfile для catalog-api і gateway (1.0 б.)

Де:

- `Services/Catalog/Catalog.Api/Dockerfile`
- `Platform.ApiGateway/Dockerfile`

Обидва файли мають етапи `build`, `publish`, `final`:

- `mcr.microsoft.com/dotnet/sdk:9.0` для компіляції.
- `mcr.microsoft.com/dotnet/aspnet:9.0` для фінального образу.
- `dotnet restore` виконується окремим шаром після копіювання `.csproj` і до `COPY . .`.
- `ASPNETCORE_URLS=http://+:8080`, `EXPOSE 8080`.

Перевірка:

```bash
podman build -t catalog-api:v1 -f Services/Catalog/Catalog.Api/Dockerfile .
podman build -t gateway:v1 -f Platform.ApiGateway/Dockerfile .
```

Очікування: обидва образи збираються. У шарі restore є всі `.csproj` проєктних залежностей, інакше `dotnet restore` для `Catalog.Api` падає.

## 3. Deployment з репліками і пробами (1.2 б.)

Де:

- `deploy/k8s/catalog-api-deployment.yaml`: `replicas: 2`, `imagePullPolicy: IfNotPresent`, `containerPort: 8080`, `livenessProbe` на `/health/live`, `readinessProbe` на `/health/ready`, `periodSeconds: 10`.
- `deploy/k8s/gateway-deployment.yaml`: ті самі поля для gateway.

Перевірка:

```bash
kubectl apply -f deploy/k8s/catalog-api-deployment.yaml -f deploy/k8s/gateway-deployment.yaml
kubectl get deployment catalog-api gateway
kubectl describe pod -l app=catalog-api
```

Очікування: `2/2` реплік, у `describe` видно обидві проби. Після `kubectl delete pod -l app=catalog-api` Deployment створює новий под. При зупиненому SQL под залишається `Running`, але стає `0/1 Ready`, не перезапускається; після повернення SQL знову стає `1/1`.

## 4. ClusterIP Service зі стабільним DNS (0.5 б.)

Де:

- `deploy/k8s/catalog-api-service.yaml`: `type: ClusterIP`, `port: 80`, `targetPort: 8080`, selector `app: catalog-api`.
- `deploy/k8s/gateway-service.yaml`: `type: ClusterIP`, `port: 80`, `targetPort: 8080`, selector `app: gateway`.

Перевірка:

```bash
kubectl get services catalog-api gateway
kubectl run dns-test --rm -i --restart=Never --image=busybox:1.37 -- wget -qO- http://catalog-api.default.svc.cluster.local/health/ready
```

Очікування: обидва сервіси мають `ClusterIP` і порт 80. Gateway звертається до `http://catalog-api`, DNS Kubernetes перетворює ім'я на адресу Service. Запит через gateway до `/api/courses` проходить у catalog-api.

## 5. ConfigMap і Secrets (0.8 б.)

Де:

- `deploy/k8s/configmap.yaml`: `gateway-config` з ключами `services__catalog-api__http__0`, `services__enrollments-api__http__0`, `services__reviews-api__http__0`, `services__payments-api__http__0`, `services__auth-api__http__0`, `services__aggregator__http__0`; `catalog-config` з Keycloak та IdentityServer; рядки Redis і RabbitMQ передаються через `catalog-secrets`.
- `deploy/k8s/README.md`: команди `kubectl create secret` для `catalog-secrets` і `gateway-secrets`, порядок застосування, перевірка.
- `deploy/k8s/catalog-api-deployment.yaml`: `envFrom` з `configMapRef` і `secretRef`.
- `deploy/k8s/gateway-deployment.yaml`: `envFrom` з `configMapRef` і `secretRef`.

Перевірка:

```bash
kubectl get configmap gateway-config catalog-config -o yaml
kubectl get secret catalog-secrets gateway-secrets
kubectl get secret gateway-secrets -o jsonpath='{.data.Jwt__SecretKey}' | base64 -d
kubectl patch configmap gateway-config --type merge -p '{"data":{"DEMO_REVISION":"2"}}'
kubectl exec deploy/gateway -- printenv DEMO_REVISION
kubectl rollout restart deploy/gateway
kubectl exec deploy/gateway -- printenv DEMO_REVISION
```

Очікування: ключі ConfigMap передаються як змінні оточення. Новий ключ стає видимим у контейнері лише після `rollout restart`. Secret декодується з Base64. У Kubernetes-маніфестах і `aspirate-output` паролі та JWT-ключ не зберігаються; вони передаються через Secrets. Dev-значення в `appsettings.json` і fallback у коді залишилися з попередніх лаб і не є частиною Kubernetes-маніфестів.

## 6. Health endpoints у всіх середовищах (0.3 б.)

Де:

- `Platform.ServiceDefaults/Extensions.cs`, метод `MapDefaultEndpoints`: `/health`, `/health/live`, `/health/ready`, `/health/startup`, `/alive` реєструються без перевірки `IsDevelopment`.
- `Services/Catalog/Catalog.Api/Program.cs`: `MapDefaultEndpoints` і `AddCatalogHealthChecks`.
- `Services/Catalog/Catalog.Api/HealthChecks/CatalogHealthChecks.cs`: SQL має тег `ready` і статус `Unhealthy`, Redis має `ready` і `Degraded`.

Перевірка:

```bash
kubectl exec deploy/catalog-api -- printenv ASPNETCORE_ENVIRONMENT
kubectl port-forward service/gateway 8080:80
curl -i http://localhost:8080/health/live
curl -i http://localhost:8080/health/ready
```

Очікування: у контейнері `Production`, обидва endpoint повертають 200. Readiness Catalog повертає 503 при недоступному SQL і залишається 200 при недоступному Redis, бо Redis має статус `Degraded`.

## Документи

- `docs/lab-10/manual-checks.md`: покроковий прогін з фактичним виводом.
- `deploy/k8s/README.md`: ручне розгортання gateway і catalog-api.
- `Platform.AppHost/aspirate-output/README.md`: секрети, образи та правки aspirate.
