# Ручне розгортання gateway і catalog-api

Маніфести описують два сервіси, які лаба вимагає створити вручну. Решта платформи
(SQL Server, Redis, RabbitMQ, Keycloak, IdentityServer, auth-api) береться з
`Platform.AppHost/aspirate-output`, бо цим сервісам потрібні робочі залежності.

## Образи

```bash
podman build -t catalog-api:v1 -f Services/Catalog/Catalog.Api/Dockerfile .
podman build -t gateway:v1 -f Platform.ApiGateway/Dockerfile .
podman tag catalog-api:v1 localhost/catalog-api:v1
podman tag gateway:v1 localhost/gateway:v1
kind load docker-image localhost/catalog-api:v1 --name lab10
kind load docker-image localhost/gateway:v1 --name lab10
```

Обидва образи слухають порт 8080. `imagePullPolicy: IfNotPresent` дозволяє kind
використовувати локальні образи без реєстру. Маніфести посилаються на
`localhost/catalog-api:v1` і `localhost/gateway:v1`, бо саме ці теги завантажуються
в kind.

## Secrets

Значення не зберігаються в репозиторії. Їх задають змінними оточення перед
створенням Secret:

```bash
export CATALOG_DB='Server=sql,1433;Database=CatalogDb;User Id=sa;Password=<password>;TrustServerCertificate=True'
export REDIS_CONNECTION='redis:6379,password=<password>'
export MESSAGING_CONNECTION='amqp://guest:<password>@messaging:5672'
export JWT_SECRET='<jwt-signing-key>'

kubectl create secret generic catalog-secrets \
  --from-literal=ConnectionStrings__CatalogDb="$CATALOG_DB" \
  --from-literal=ConnectionStrings__redis="$REDIS_CONNECTION" \
  --from-literal=ConnectionStrings__messaging="$MESSAGING_CONNECTION" \
  --from-literal=Jwt__SecretKey="$JWT_SECRET" \
  --dry-run=client -o yaml | kubectl apply -f -

kubectl create secret generic gateway-secrets \
  --from-literal=Jwt__SecretKey="$JWT_SECRET" \
  --dry-run=client -o yaml | kubectl apply -f -
```

Якщо `gateway-secrets` уже створений для aspirate, `kubectl apply` оновлює його
замість помилки `AlreadyExists`.

Значення `CATALOG_DB`, `REDIS_CONNECTION`, `MESSAGING_CONNECTION` і `JWT_SECRET`
мають збігатися з тими, що використовує решта платформи. Їх можна взяти з
Secret-ів aspirate:

```bash
kubectl get secret catalog-api-secrets -o jsonpath='{.data.ConnectionStrings__CatalogDb}' | base64 -d
kubectl get secret catalog-api-secrets -o jsonpath='{.data.ConnectionStrings__redis}' | base64 -d
kubectl get secret catalog-api-secrets -o jsonpath='{.data.ConnectionStrings__messaging}' | base64 -d
kubectl get secret gateway-secrets -o jsonpath='{.data.Jwt__SecretKey}' | base64 -d
```

## Застосування

Якщо aspirate-платформа вже працює, замінити тільки gateway і catalog:

```bash
kubectl delete deployment catalog-api gateway --ignore-not-found
kubectl delete service catalog-api gateway --ignore-not-found
kubectl apply -f deploy/k8s/configmap.yaml
kubectl apply -f deploy/k8s/catalog-api-deployment.yaml
kubectl apply -f deploy/k8s/catalog-api-service.yaml
kubectl apply -f deploy/k8s/gateway-deployment.yaml
kubectl apply -f deploy/k8s/gateway-service.yaml
```

Перед стартом catalog треба створити і наповнити `CatalogDb`, бо в Production
`Catalog.Api` не виконує міграції:

```bash
SA_PASSWORD=$(kubectl get secret sql-secrets -o jsonpath='{.data.MSSQL_SA_PASSWORD}' | base64 -d)

kubectl exec -i sql-0 -- /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$SA_PASSWORD" -C \
  -Q "IF DB_ID('CatalogDb') IS NULL CREATE DATABASE CatalogDb"

sed '1s/^\xEF\xBB\xBF//' db/p2/ef-initial.sql | \
  kubectl exec -i sql-0 -- /opt/mssql-tools18/bin/sqlcmd \
    -S localhost -U sa -P "$SA_PASSWORD" -C -d CatalogDb

kubectl exec -i sql-0 -- /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$SA_PASSWORD" -C -d CatalogDb < db/p2/seed.sql
```

Для повної платформи створюється й `EnrollmentsDb`:

```bash
kubectl exec -i sql-0 -- /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$SA_PASSWORD" -C \
  -Q "IF DB_ID('EnrollmentsDb') IS NULL CREATE DATABASE EnrollmentsDb"

kubectl exec -i sql-0 -- /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$SA_PASSWORD" -C -d EnrollmentsDb < db/p1/schema.sql

kubectl exec -i sql-0 -- /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$SA_PASSWORD" -C -d EnrollmentsDb < db/p1/procedures.sql

kubectl exec -i sql-0 -- /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$SA_PASSWORD" -C -d EnrollmentsDb < db/p1/seed.sql
```

## Перевірка

```bash
kubectl get pods,services
kubectl describe pod -l app=catalog-api
kubectl port-forward service/gateway 8080:80
```

У методичці запит `/api/products`; у цьому домені це `/api/courses`. Після Лаб. 09
запит без токена повертає 401:

```bash
curl -i http://localhost:8080/api/courses
```

Токен береться з auth-api:

```bash
TOKEN=$(curl -s -X POST http://localhost:8080/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"userName":"admin","password":"Admin@12345"}' | jq -r .accessToken)

curl -i http://localhost:8080/api/courses -H "Authorization: Bearer $TOKEN"
```

Перевірка DNS усередині кластера:

```bash
kubectl run dns-test --rm -i --restart=Never --image=busybox:1.37 -- \
  wget -qO- http://catalog-api.default.svc.cluster.local/health/ready
```

Перевірка ConfigMap і Secret:

```bash
kubectl get configmap gateway-config -o yaml
kubectl get secret gateway-secrets -o jsonpath='{.data.Jwt__SecretKey}' | base64 -d
```

Зміна ConfigMap не потрапляє в контейнер до перезапуску:

```bash
kubectl rollout restart deployment/gateway
```

## Поведінка проб

`livenessProbe` викликає `/health/live`, тому при недоступній базі контейнер не
перезапускається. `readinessProbe` викликає `/health/ready`; Catalog перевіряє SQL
як обов'язкову залежність і Redis як degraded, тому при зупиненому SQL под
залишається Running, але стає NotReady і виключається з Service.

Для демонстрації: `kubectl delete pod -l app=catalog-api` і
`kubectl scale statefulset/sql --replicas=0`. Після перевірки повернути
`kubectl scale statefulset/sql --replicas=1`.
