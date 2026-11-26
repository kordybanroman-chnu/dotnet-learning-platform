# Лаб. 10: ручні сценарії

Прогін виконано на Arch Linux з kind 0.34.0-alpha на rootless Podman 6.2.1. Docker Desktop у середовищі відсутній, тому кластер створений через kind. Усі команди нижче виконані в цьому репозиторії.

## 1. Кластер

```bash
KIND_EXPERIMENTAL_PROVIDER=podman \
systemd-run --scope --user -p Delegate=yes \
kind create cluster --name lab10
kubectl get nodes
```

Результат:

```text
NAME                  STATUS   ROLES           AGE   VERSION
lab10-control-plane   Ready    control-plane   18m   v1.37.0
```

## 2. Образи

Образи gateway і catalog збираються з Dockerfile:

```bash
podman build -t catalog-api:v1 -f Services/Catalog/Catalog.Api/Dockerfile .
podman build -t gateway:v1 -f Platform.ApiGateway/Dockerfile .
```

Решта проєктів збирається SDK-публікацією:

```bash
export DOCKER_HOST=unix:///run/user/$(id -u)/podman/podman.sock

dotnet publish Services/Auth/Auth.Api/Auth.Api.csproj -c Release /t:PublishContainer -p:ContainerImageTag=v1
dotnet publish Platform.IdentityServer/Platform.IdentityServer.csproj -c Release /t:PublishContainer -p:ContainerImageTag=v1
dotnet publish Services/Enrollments/Enrollments.Api/Enrollments.Api.csproj -c Release /t:PublishContainer -p:ContainerImageTag=v1
dotnet publish Services/Reviews/Reviews.WebApi/Reviews.WebApi.csproj -c Release /t:PublishContainer -p:ContainerImageTag=v1
dotnet publish Platform.Aggregator/Platform.Aggregator.csproj -c Release /t:PublishContainer -p:ContainerImageTag=v1
dotnet publish Services/Payments/Payments.Api/Payments.Api.csproj -c Release /t:PublishContainer -p:ContainerImageTag=v1
```

Образам задаються теги, які очікує aspirate:

```bash
podman tag localhost/auth-api:v1 localhost:5001/auth-api:v1
podman tag localhost/enrollments-api:v1 localhost:5001/enrollments-api:v1
podman tag localhost/platform-identityserver:v1 localhost:5001/identityserver:v1
podman tag localhost/reviews-webapi:v1 localhost:5001/reviews-api:v1
podman tag localhost/platform-aggregator:v1 localhost:5001/aggregator:v1
podman tag localhost/payments-api:v1 localhost:5001/payments-api:v1
podman tag catalog-api:v1 localhost:5001/catalog-api:v1
podman tag gateway:v1 localhost:5001/gateway:v1
podman tag catalog-api:v1 localhost/catalog-api:v1
podman tag gateway:v1 localhost/gateway:v1

for img in aggregator auth-api catalog-api enrollments-api gateway identityserver payments-api reviews-api; do
  kind load docker-image "localhost:5001/$img:v1" --name lab10
done

kind load docker-image localhost/catalog-api:v1 --name lab10
kind load docker-image localhost/gateway:v1 --name lab10
```

## 3. Aspirate

```bash
cd Platform.AppHost
aspirate init --non-interactive --disable-secrets --container-builder podman \
  --container-image-tag v1 --container-registry localhost:5001

aspirate generate --non-interactive --disable-secrets --skip-build --include-dashboard \
  --container-builder podman --container-image-tag v1 \
  --container-registry localhost:5001 --image-pull-policy IfNotPresent \
  --parameter sql-password=<value> \
  --parameter jwt-secret=<value> \
  --parameter mongo-user=<value> \
  --parameter mongo-password=<value> \
  --parameter keycloak-admin=<value> \
  --parameter keycloak-admin-password=<value>
```

`aspirate generate` створює `aspirate-output` з Deployments, StatefulSets, Services і kustomize ConfigMaps. Перед комітом значення секретів замінені на `secretRef`, а `mongo-init` перетворений на Job. Перелік потрібних Secrets є в `Platform.AppHost/aspirate-output/README.md`. Прапорець `--include-dashboard` потрібен для non-interactive режиму; `dashboard.yaml` видалений після генерації, щоб не витрачати 512 Mi пам'яті.

Перевірка відсутності відкритих секретів:

```bash
grep -RniE 'Pass@word1|platform-development-jwt-secret-key|Passw0rd1|admin123|eBggSYt8' Platform.AppHost/aspirate-output
```

Результат: збігів немає.

## 4. Secrets

```bash
kubectl create secret generic sql-secrets --from-literal=MSSQL_SA_PASSWORD=<value>
kubectl create secret generic redis-secrets --from-literal=REDIS_PASSWORD=<value>
kubectl create secret generic messaging-secrets --from-literal=RABBITMQ_DEFAULT_PASS=<value>
kubectl create secret generic mongo-secrets --from-literal=MONGO_INITDB_ROOT_PASSWORD=<value>
kubectl create secret generic mongo-init-secrets --from-literal=ConnectionStrings__mongo=<uri>
kubectl create secret generic keycloak-secrets --from-literal=KC_BOOTSTRAP_ADMIN_PASSWORD=<value>
kubectl create secret generic catalog-api-secrets \
  --from-literal=ConnectionStrings__CatalogDb=<uri> \
  --from-literal=ConnectionStrings__redis=<uri> \
  --from-literal=ConnectionStrings__messaging=<uri> \
  --from-literal=Jwt__SecretKey=<value>
kubectl create secret generic gateway-secrets --from-literal=Jwt__SecretKey=<value>
kubectl create secret generic auth-api-secrets \
  --from-literal=ConnectionStrings__IdentityDb=<uri> \
  --from-literal=Jwt__SecretKey=<value>
kubectl create secret generic enrollments-api-secrets \
  --from-literal=ConnectionStrings__EnrollmentsDb=<uri> \
  --from-literal=ConnectionStrings__messaging=<uri> \
  --from-literal=Jwt__SecretKey=<value>
kubectl create secret generic identityserver-secrets --from-literal=ConnectionStrings__IdentityServerDb=<uri>
kubectl create secret generic reviews-api-secrets \
  --from-literal=ConnectionStrings__ReviewsMongo=<uri> \
  --from-literal=ConnectionStrings__messaging=<uri> \
  --from-literal=Jwt__SecretKey=<value>
kubectl create secret generic payments-api-secrets --from-literal=Jwt__SecretKey=<value>
kubectl create secret generic aggregator-secrets --from-literal=ConnectionStrings__redis=<uri>
```

## 5. Платформа з aspirate

```bash
kubectl apply -k Platform.AppHost/aspirate-output
kubectl get pods
```

Після aspirate apply gateway і catalog мають по 1 репліці, як у згенерованих маніфестах:

```text
NAME                          READY   STATUS
catalog-api-674c4cb5f7-b85qc  1/1     Running
gateway-6b87574746-pwr8x      1/1     Running
```

Job `mongo-init` може бути `Completed` до видалення за TTL 120 с; це одноразова ініціалізація replica set, а не постійний сервіс. Повний фінальний стан після ручного розгортання з 2 репліками наведений у розділі 7.

Каталог бази створюється окремо, бо в Production міграції Catalog вимкнені:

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

`EnrollmentsDb` створюється з SQL-скриптів, бо Enrollments працює через Dapper і не має EF-міграцій:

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

Перевірка кількості курсів і студентів:

```text
Courses
-----------
          3

Students
-----------
          3
```

## 6. Gateway і Catalog через aspirate

```bash
kubectl port-forward svc/gateway 8080:8080
```

Без токена:

```bash
curl -i http://localhost:8080/api/courses
```

Результат: `HTTP/1.1 401`.

Логін і запит з токеном:

```bash
TOKEN=$(curl -s -X POST http://localhost:8080/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"userName":"admin","password":"Admin@12345"}' | jq -r .accessToken)

curl -i http://localhost:8080/api/courses -H "Authorization: Bearer $TOKEN"
```

Результат: `HTTP/1.1 200`, у тілі 3 курси, перший `ASP.NET Core API`. У логах gateway є маршрут `catalog` з кодом 200.

## 7. Ручне розгортання

Значення для ручних Secrets беруться з уже створених Secret-ів aspirate:

```bash
CATALOG_DB=$(kubectl get secret catalog-api-secrets -o jsonpath='{.data.ConnectionStrings__CatalogDb}' | base64 -d)
REDIS_CONNECTION=$(kubectl get secret catalog-api-secrets -o jsonpath='{.data.ConnectionStrings__redis}' | base64 -d)
MESSAGING_CONNECTION=$(kubectl get secret catalog-api-secrets -o jsonpath='{.data.ConnectionStrings__messaging}' | base64 -d)
JWT_SECRET=$(kubectl get secret gateway-secrets -o jsonpath='{.data.Jwt__SecretKey}' | base64 -d)
export CATALOG_DB REDIS_CONNECTION MESSAGING_CONNECTION JWT_SECRET
```

Створення Secrets ідемпотентне, бо `gateway-secrets` уже існує з aspirate:

```bash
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

Заміна gateway і catalog на власні маніфести:

```bash
kubectl delete deployment catalog-api gateway --ignore-not-found
kubectl delete service catalog-api gateway --ignore-not-found
kubectl apply -f deploy/k8s/configmap.yaml
kubectl apply -f deploy/k8s/catalog-api-deployment.yaml
kubectl apply -f deploy/k8s/catalog-api-service.yaml
kubectl apply -f deploy/k8s/gateway-deployment.yaml
kubectl apply -f deploy/k8s/gateway-service.yaml
```

Стан робочих навантажень:

```text
NAME                              READY   UP-TO-DATE   AVAILABLE
deployment.apps/catalog-api       2/2     2            2
deployment.apps/gateway           2/2     2            2

NAME                         READY   AGE
statefulset.apps/keycloak    1/1     14m
statefulset.apps/messaging   1/1     14m
statefulset.apps/mongo       1/1     14m
statefulset.apps/redis       1/1     14m
statefulset.apps/sql         1/1     14m
```

Фінальний стан подів після ручного розгортання:

```text
NAME                               READY   STATUS    RESTARTS   AGE
aggregator-568c54645d-5wfct        1/1     Running   0          9m19s
auth-api-77d64d8cbd-q7nmm          1/1     Running   0          9m19s
catalog-api-5bc65dcd5-qjc94        1/1     Running   0          39s
catalog-api-5bc65dcd5-vx8vw        1/1     Running   0          41s
enrollments-api-674579b44f-hp7vn   1/1     Running   0          9m19s
gateway-74df56bddb-8j9m4           1/1     Running   0          41s
gateway-74df56bddb-xk82n           1/1     Running   0          40s
identityserver-77c7f5c786-swfk5    1/1     Running   0          9m19s
keycloak-0                         1/1     Running   0          18m
messaging-0                        1/1     Running   0          22m
mongo-0                            1/1     Running   0          19m
payments-api-79c747897-f7wmw       1/1     Running   0          9m19s
redis-0                            1/1     Running   0          22m
reviews-api-558d5bf797-jhmqf       1/1     Running   0          9m19s
sql-0                              1/1     Running   0          4m28s
```

Параметри Deployment:

```text
2 IfNotPresent 8080
```

Проби в `kubectl describe pod -l app=catalog-api`:

```text
Liveness:   http-get http://:8080/health/live delay=0s timeout=1s period=10s
Readiness:  http-get http://:8080/health/ready delay=0s timeout=1s period=10s
Environment Variables from:
  catalog-config   ConfigMap  Optional: false
  catalog-secrets  Secret     Optional: false
```

Перевірка через ручний Service:

```bash
kubectl port-forward service/gateway 8080:80

curl -i http://localhost:8080/api/courses
```

Результат: 401 без токена, 200 з токеном, 3 курси.

## 8. Відновлення пода

```bash
POD=$(kubectl get pod -l app=catalog-api -o jsonpath='{.items[0].metadata.name}')
kubectl delete pod "$POD"
```

Результат:

```text
pod "catalog-api-94c47c655-d5dbc" deleted
NAME                          READY   STATUS    RESTARTS   AGE
catalog-api-94c47c655-6jscc   1/1     Running   0          16s
catalog-api-94c47c655-p8m4d   1/1     Running   0          13m
```

Deployment створив новий под, обидві репліки стали `1/1`.

## 9. Readiness при недоступній базі

```bash
kubectl scale statefulset/sql --replicas=0
kubectl wait --for=delete pod -l app=sql --timeout=120s
```

Після 40 секунд:

```text
NAME                          READY   STATUS    RESTARTS   AGE
catalog-api-94c47c655-d5dbc   0/1     Running   0          11m
catalog-api-94c47c655-p8m4d   0/1     Running   0          12m

NAME          ENDPOINTS   AGE
catalog-api               12m

catalog-api-94c47c655-d5dbc restarts=0 ready=false
catalog-api-94c47c655-p8m4d restarts=0 ready=false
```

Поди залишилися `Running`, readiness став `0/1`, endpoints порожні, рестартів немає. Це показує, що liveness не вбиває контейнер при збої залежності.

Після повернення SQL:

```bash
kubectl scale statefulset/sql --replicas=1
kubectl wait --for=condition=Ready pod/sql-0 --timeout=180s
```

Результат:

```text
NAME                          READY   STATUS    RESTARTS   AGE
catalog-api-94c47c655-d5dbc   1/1     Running   0          11m
catalog-api-94c47c655-p8m4d   1/1     Running   0          12m

NAME          ENDPOINTS                           AGE
catalog-api   10.244.0.31:8080,10.244.0.36:8080   13m
```

## 10. ConfigMap і Secret

```bash
kubectl patch configmap gateway-config --type merge -p '{"data":{"DEMO_REVISION":"2"}}'
kubectl exec deploy/gateway -- printenv DEMO_REVISION
```

Результат: контейнер не бачить ключ, команда завершується з кодом 1.

```bash
kubectl rollout restart deploy/gateway
kubectl exec deploy/gateway -- printenv DEMO_REVISION
```

Результат: `2`.

Secret декодується з Base64:

```bash
kubectl get secret gateway-secrets -o jsonpath='{.data.Jwt__SecretKey}' | base64 -d | wc -c
```

Результат: `52`. Значення збігається з ключем підпису JWT у конфігурації платформи, але не лежить у репозиторії.

Після перевірки ключ `DEMO_REVISION` видалений з ConfigMap, gateway перезапущений.

## 11. DNS

```bash
kubectl run dns-test --rm -i --restart=Never --image=busybox:1.37 -- \
  wget -qO- http://catalog-api.default.svc.cluster.local/health/ready
```

Результат:

```text
{"status":"Healthy","totalDurationMs":4,"checks":[...]}
```

Gateway звертається до `http://catalog-api`, а не за IP. DNS Kubernetes перетворює ім'я Service на адресу пода.

## 12. Обмеження середовища

- Docker Desktop немає, тому використаний kind на rootless Podman. Маніфести від цього не змінюються.
- Реєстр образів не використовується: образи завантажуються в kind командою `kind load docker-image`.
- У методичці `/api/products`; у цьому домені це `/api/courses`.
- Після Лаб. 09 запит без Bearer-токена повертає 401. Це очікувано.
- `mongo-init` є Job, а не Deployment, бо ініціалізація replica set одноразова.
- `Platform.AppHost/aspirate-state.json` містить згенеровані паролі й доданий у `.gitignore`.
