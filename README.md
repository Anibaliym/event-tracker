# EventTracking

API REST para centralizar eventos de aplicaciones web. Recibe visitas, clics y eventos personalizados mediante `POST /api/events`. Cada envío válido a ese endpoint registra un evento independiente. Repetir un envío puede duplicar el recuento.

## Arquitectura y tecnologías

La solución `EventTracking.sln` tiene un único proyecto C# con ASP.NET Core 10, controladores, inyección de dependencias y acceso asíncrono a PostgreSQL mediante EF Core 10 y Npgsql. Swashbuckle genera la documentación OpenAPI.

1. `Controllers/EventsController` recibe el DTO `DTOs/CreateEventRequest`, obtiene la dirección remota del servidor y delega con el token de cancelación.
2. `Services/EventService` implementa `IEventService`, normaliza y valida el evento y busca una aplicación activa.
3. `Data/EventTrackingDbContext` persiste las entidades de `Entities/`. Cada aplicación puede tener varios eventos. La clave foránea impide eliminar una aplicación con eventos. Los mapeos y migraciones están en `Data/Configurations` y `Data/Migrations`.
4. `ApplicationsController` y `EventsController` delegan las lecturas a servicios que proyectan DTOs sin seguimiento. PostgreSQL aplica filtros, paginación y agrupaciones.
5. `Program.cs` configura CORS, proxies, límites, errores, dependencias y Swagger.

## Instalación y ejecución local

Necesitas el SDK de .NET 10, acceso a NuGet para restaurar paquetes y una instancia PostgreSQL accesible con la base `event_tracking_db`. Para migrar necesitas permisos de modificación del esquema. En ejecución utiliza una cuenta con permisos limitados a las operaciones necesarias.

Desde la raíz de la solución, ejecuta

```sh
dotnet --version
dotnet restore
dotnet tool restore
dotnet ef --version
dotnet build
```

### Conexión de Development

El proyecto ya incluye un UserSecretsId. Guarda la conexión en la clave `ConnectionStrings:EventTracking` fuera del repositorio. Si ya está configurada, omite este paso. En zsh puedes introducir la cadena completa sin dejar su valor literal en el historial.

```zsh
read -rs 'dbConnection?Conexión Npgsql para event_tracking_db: '
echo
dotnet user-secrets set "ConnectionStrings:EventTracking" "$dbConnection" --project EventTracking.Api
unset dbConnection
```

Incluye Host, Port, Database, Username y Password con los datos de tu instancia. User Secrets está destinado al desarrollo local. No publiques su contenido ni lo copies a appsettings.json.

### Migraciones

Comprueba en tu cliente SQL que `SELECT current_database();` devuelve `event_tracking_db` y que la API tiene el mismo destino. Revisa las migraciones antes de aplicar las pendientes.

```sh
dotnet ef migrations list --project EventTracking.Api -- --environment Development
dotnet ef database update --project EventTracking.Api -- --environment Development
```

`InitialCreate` crea las tablas y los índices. `AddEventIpAddress` agrega la columna opcional de IP. Arrancar la API no aplica migraciones. Para registrar eventos debe existir una fila activa en `applications` con el código en minúsculas. Las migraciones no crean la aplicación `portfolio`.

### Iniciar la API

```sh
dotnet run --project EventTracking.Api --launch-profile http
```

En Development, abre [Swagger UI](http://localhost:5210/swagger/index.html) o [OpenAPI JSON](http://localhost:5210/swagger/v1/swagger.json). Detén el proceso con Ctrl+C antes de reiniciarlo tras recompilar. Para recarga durante el desarrollo usa `dotnet watch --project EventTracking.Api run --launch-profile http`.

## Operaciones y acceso

| Método y ruta | Acceso | Operación |
| --- | --- | --- |
| POST /api/events | Público | Registra un evento de una aplicación activa. |
| POST /api/applications | Administrativo | Crea una aplicación con código único. |
| GET /api/applications | Administrativo | Lista por nombre. `isActive` opcional admite true o false. |
| GET /api/applications/{code} | Administrativo | Busca por código recortado y en minúsculas. Incluye aplicaciones inactivas. |
| GET /api/events | Administrativo | Filtra y pagina eventos, incluidos los de aplicaciones inactivas. |
| GET /api/events/{id} | Administrativo | Busca por UUID y devuelve el evento con su aplicación e IP disponible. |
| GET /api/events/summary | Administrativo | Cuenta eventos y visitas page_view, con desglose dinámico por tipo. |
| GET /api/events/statistics | Administrativo | Agrupa por dimensión o período UTC. |

### Clave administrativa

Los seis GET y `POST /api/applications` exigen el encabezado `X-Admin-Api-Key`. Sin clave configurada o sin credencial válida devuelven 401. El código de aplicación es público y no concede acceso administrativo. La clave permite leer **todas** las aplicaciones, metadatos y direcciones IP disponibles. No la incluyas en frontend, URLs, registros, archivos compartidos ni capturas. En producción usa HTTPS y proporciona `AdminApiKey__Key` desde el gestor de secretos. Para rotarla actualiza el valor en servidor y clientes autorizados.

En desarrollo genera una clave aleatoria en tu gestor de contraseñas y guárdala allí. Desde la raíz, en zsh, introdúcela cuando se solicite. Este comando actualiza únicamente la clave administrativa en User Secrets.

```zsh
read -rs 'adminKey?Clave administrativa: '
echo
dotnet user-secrets set "AdminApiKey:Key" "$adminKey" --project EventTracking.Api
unset adminKey
```

Reinicia la API. En [Swagger](http://localhost:5210/swagger/index.html), selecciona **Authorize**, pega solo la clave, confirma y ejecuta un GET con **Try it out**. En Postman usa **Authorization → API Key**, nombre `X-Admin-Api-Key`, valor privado y ubicación **Header**. Para probar `POST /api/events` selecciona **No Auth**. El archivo HTTP utiliza la variable `AdminApiKey__Key` del proceso de VS Code mediante REST Client. User Secrets no define variables en el editor. Evita guardar la clave en el archivo HTTP.

### POST /api/applications

Envía JSON con la clave administrativa en el encabezado. El nombre es obligatorio (hasta 100 caracteres). El código es obligatorio y único (hasta 50 letras A-Z, números, guiones o guiones bajos). Ambos se recortan y el código se convierte a minúsculas. Si omites `isActive`, se usa true.

```json
{"name":"Mi tienda","code":"mi-tienda","isActive":true}
```

La respuesta 201 incluye id, name, code, isActive y createdAt. El encabezado Location apunta a `GET /api/applications/mi-tienda`. Usa el código devuelto en `applicationCode` al enviar eventos. Una aplicación inactiva no recibe eventos. Un código ocupado devuelve 409 sin actualizar la aplicación existente. Los datos inválidos devuelven 400 y la falta de credenciales válidas devuelve 401.

### Filtros y resultados

- Los tres GET de colección de eventos aceptan `applicationCode`, `from` y `to`. Sin código se consultan todas las aplicaciones. El inicio se incluye y el fin se excluye. Usa ISO 8601, por ejemplo `2026-03-01` a `2026-04-01` para marzo completo. Sin hora se usa medianoche UTC. Sin zona se asume UTC. Codifica el signo + como %2B en los desplazamientos.
- Listado y estadísticas admiten además `eventType` y `path`. Código y tipo se recortan y convierten a minúsculas. Los demás filtros usan coincidencia exacta. Los filtros se combinan con AND.
- Solo el listado permite `sessionId` (UUID), `deviceType`, `browser`, `operatingSystem`, `referrer`, `page` (desde 1), `pageSize` (1 a 100, predeterminado 50) e `includeIpAddress` (false por defecto). Orden descendente por fecha y UUID. Ejemplo de segunda página con filtros combinados
  `GET /api/events?applicationCode=portfolio&eventType=page_view&path=/&browser=Chrome&page=2&pageSize=10`.
- Las estadísticas requieren `groupBy`. Usa `day` o `month` para orden cronológico UTC. Usa `eventType`, `path`, `referrer`, `browser`, `deviceType` u `operatingSystem` para orden por frecuencia descendente. Los nulos aparecen como «Sin información». El parámetro `limit` recorta grupos (1 a 500, predeterminado 100). El total corresponde a todos los eventos filtrados. Ejemplo para los diez navegadores más frecuentes
  `GET /api/events/statistics?applicationCode=portfolio&groupBy=browser&limit=10`.
- Las consultas agregadas no estiman visitantes por IP. El listado solo incluye IP si se solicita y está disponible. El detalle la incluye siempre que exista. Evita exportar estos datos sin necesidad y aplica las medidas de retención también a las exportaciones.

Los GET correctos devuelven 200. Sin coincidencias se obtienen listas vacías y contadores en cero. Consultar por código o UUID inexistente devuelve 404. Los parámetros inválidos producen 400. También se aplican 429 por cuota y 500 por error interno. Los errores de la API usan ProblemDetails.

### Ejemplos de GET y respuestas 200

Datos ilustrativos. Reemplaza el UUID por uno obtenido en el listado.

#### Listar aplicaciones

`GET /api/applications?isActive=true`

```json
[
  {
    "id": "82a70223-321b-42e8-97f8-090a9a195975",
    "name": "Portfolio",
    "code": "portfolio",
    "isActive": true,
    "createdAt": "2026-01-01T00:00:00Z"
  }
]
```

#### Consultar aplicación

`GET /api/applications/portfolio`

```json
{
  "id": "82a70223-321b-42e8-97f8-090a9a195975",
  "name": "Portfolio",
  "code": "portfolio",
  "isActive": true,
  "createdAt": "2026-01-01T00:00:00Z"
}
```

#### Consultar eventos

`GET /api/events?applicationCode=portfolio&page=1&pageSize=50`

```json
{
  "items": [
    {
      "id": "05227719-abe2-497d-9cb6-5bc86a188776",
      "applicationCode": "portfolio",
      "applicationName": "Portfolio",
      "eventType": "page_view",
      "sessionId": null,
      "path": "/",
      "referrer": null,
      "deviceType": null,
      "browser": null,
      "operatingSystem": null,
      "metadata": {
        "source": "demo"
      },
      "createdAt": "2026-01-01T00:00:00Z"
    }
  ],
  "page": 1,
  "pageSize": 50,
  "totalItems": 1,
  "totalPages": 1
}
```

#### Consultar detalle de evento

`GET /api/events/05227719-abe2-497d-9cb6-5bc86a188776`

```json
{
  "id": "05227719-abe2-497d-9cb6-5bc86a188776",
  "applicationCode": "portfolio",
  "applicationName": "Portfolio",
  "eventType": "page_view",
  "sessionId": null,
  "path": "/",
  "referrer": null,
  "deviceType": null,
  "browser": null,
  "operatingSystem": null,
  "metadata": {
    "source": "demo"
  },
  "createdAt": "2026-01-01T00:00:00Z",
  "ipAddress": "192.0.2.1",
  "application": {
    "id": "82a70223-321b-42e8-97f8-090a9a195975",
    "name": "Portfolio",
    "code": "portfolio",
    "isActive": true,
    "createdAt": "2026-01-01T00:00:00Z"
  }
}
```

#### Resumir eventos

`GET /api/events/summary?applicationCode=portfolio`

```json
{
  "applicationCode": "portfolio",
  "totalEvents": 1,
  "pageViews": 1,
  "eventsByType": [
    {
      "eventType": "page_view",
      "count": 1
    }
  ]
}
```

#### Agrupar eventos

`GET /api/events/statistics?eventType=page_view&groupBy=path`

```json
{
  "applicationCode": null,
  "groupBy": "path",
  "totalEvents": 1,
  "items": [
    {
      "value": "/",
      "count": 1
    }
  ]
}
```

## POST /api/events

Envía JSON con Content-Type `application/json`. El cuerpo admite hasta 16 384 bytes. El código de aplicación es público. El endpoint no exige autenticación y los datos enviados por el cliente no prueban su identidad.

| Campo | Regla |
| --- | --- |
| applicationCode | Obligatorio, hasta 50 caracteres. Se recorta y convierte a minúsculas. |
| eventType | Obligatorio, hasta 50 caracteres. Tras recortar y convertir a minúsculas admite a-z, 0-9 y guion bajo. |
| sessionId | UUID opcional. Si falta, se guarda NULL. |
| path | Obligatorio para page_view. Ruta con / inicial o URL HTTP(S). Se guarda la ruta sin consulta ni fragmento, hasta 500 caracteres. |
| referrer | Hostname o URL HTTP(S). Se conserva solo el hostname, hasta 255 caracteres. Se rechazan IP literales. |
| deviceType | Opcional, hasta 30 caracteres. |
| browser, operatingSystem | Opcionales, hasta 50 caracteres cada uno. |
| metadata | Objeto JSON opcional, hasta 4096 bytes UTF-8 incluida su sintaxis. Se guarda en jsonb. |

El servidor genera el UUID y la fecha UTC. No incluyas IP, credenciales ni datos personales en la ruta o los metadatos.

### Pruebas manuales

Abre [EventTracking.Api.http](EventTracking.Api/EventTracking.Api.http) en un cliente HTTP compatible y ajusta `@baseUrl` y `@appCode`. Cada 204 **guarda un evento real**. Usa una aplicación de pruebas si está disponible. Los ejemplos válidos llevan la marca `metadata.source = qa_http`.

```sh
curl -i http://localhost:5210/api/events \
  -H 'Content-Type: application/json' \
  -d '{"applicationCode":"portfolio","eventType":"page_view","path":"/qa/inicio","metadata":{"source":"qa_http"}}'
```

La respuesta correcta es `HTTP/1.1 204 No Content`, sin cuerpo. Si omites la ruta en una visita, por ejemplo

```json
{"applicationCode":"portfolio","eventType":"page_view"}
```

recibirás un error `application/problem+json` con estos campos, entre otros

```json
{"title":"Bad Request","status":400,"detail":"Path es obligatorio para page_view."}
```

| HTTP | Motivo |
| --- | --- |
| 400 | Datos inválidos, JSON mal formado o metadata fuera de límite. |
| 404 | Aplicación desconocida o inactiva. |
| 413 | Cuerpo de solicitud demasiado grande. |
| 429 | Cuota agotada. Espera a la siguiente ventana. |
| 500 | Error interno. Usa el identificador de traza para investigar en los registros técnicos. |

## Configuración del despliegue

Las variables de entorno usan doble guion bajo para las claves anidadas y prevalecen sobre los archivos JSON. Configura `ConnectionStrings__EventTracking` mediante el gestor de secretos del entorno. Mantén `ASPNETCORE_ENVIRONMENT=Production` fuera de desarrollo.

| Variable | Valor inicial | Uso |
| --- | --- | --- |
| Cors__AllowedOrigins__0 | https://ayanez.cl | Origen exacto, sin barra final. |
| Cors__DevelopmentOrigins__0 | http://localhost:5173 | Solo en Development. |
| RateLimiting__PerIp | 60 | Solicitudes por dirección y ventana. |
| RateLimiting__Global | 1000 | Solicitudes por instancia y ventana. |
| RateLimiting__WindowSeconds | 60 | Duración de la ventana fija en segundos. |
| EventTracking__StoreIpAddress | true | Persistencia de IP. |
| ReverseProxy__KnownProxies__0 | Sin configurar | IP exacta del proxy inmediato. |

Para añadir orígenes usa índices sucesivos. CORS permite POST con Content-Type desde los orígenes configurados. CORS restringe navegadores, pero clientes como curl y Postman pueden enviar peticiones sin ese control. Las cuotas son locales a cada proceso, sin cola ni contador compartido entre réplicas.

## IP de origen y proxies

La migración `AddEventIpAddress` añade `events.ip_address` como `inet` opcional. Los eventos anteriores conservan NULL. El servidor toma la IP de la conexión y convierte direcciones IPv4 mapeadas en IPv6 a IPv4. El DTO y la respuesta pública no incluyen la IP. En desarrollo local puedes ver 127.0.0.1 o ::1.

- `EventTracking:StoreIpAddress` está habilitado en appsettings.json. Para desactivar el almacenamiento, establece `EventTracking__StoreIpAddress=false` y reinicia la API. Los eventos nuevos guardarán NULL. La limitación por IP sigue funcionando en memoria.
- `ReverseProxy:KnownProxies` está vacío por defecto. La API ignora X-Forwarded-For y usa la conexión directa tanto para el límite como para el registro. Si hay un proxy sin configurar, sus clientes compartirán cuota y se registrará la IP del proxy.
- Para un único salto, configura la dirección exacta del proxy inmediato, por ejemplo `ReverseProxy__KnownProxies__0=10.0.0.10`, y reinicia. Usa solo direcciones que controles. El proxy debe sobrescribir X-Forwarded-For con la IP que observa. La API procesa únicamente la última entrada si la conexión procede de un proxy autorizado. Restringe el acceso directo al servidor cuando lo publiques detrás del proxy.

## Privacidad y retención

Trata la IP como un dato potencialmente identificable. Documenta el propósito de la recogida, informa a los visitantes y desactiva el registro si no es necesario. Limita el acceso a la columna y las copias de seguridad. Evita incluir IP en informes públicos, registros de diagnóstico o exportaciones. Revisa también los registros del proxy.

Define el plazo mínimo necesario según la finalidad. Al vencer, programa un proceso interno para poner solo ip_address en NULL según created_at y establece la caducidad de las copias de seguridad. No se ha programado una purga automática. Desactivar la captura no borra las IP previas.

## Estadísticas básicas

Estas consultas excluyen los ejemplos marcados con `qa_http`. El recuento de sesiones distintas ignora los valores NULL y no representa usuarios únicos.

### Eventos y sesiones por día UTC durante los últimos siete días, incluido hoy

```sql
SELECT (e.created_at AT TIME ZONE 'UTC')::date AS dia_utc,
       e.event_type, count(*) AS eventos,
       count(DISTINCT e.session_id) AS sesiones
FROM events e
JOIN applications a ON a.id = e.application_id
WHERE a.code = 'portfolio'
  AND e.created_at >= (date_trunc('day', now() AT TIME ZONE 'UTC') - interval '6 days') AT TIME ZONE 'UTC'
  AND (e.metadata ->> 'source') IS DISTINCT FROM 'qa_http'
GROUP BY 1, 2
ORDER BY 1 DESC, 3 DESC;
```

### Diez rutas con más visitas en los últimos 30 días

```sql
SELECT e.path, count(*) AS visitas
FROM events e
JOIN applications a ON a.id = e.application_id
WHERE a.code = 'portfolio' AND e.event_type = 'page_view'
  AND e.created_at >= now() - interval '30 days'
  AND (e.metadata ->> 'source') IS DISTINCT FROM 'qa_http'
GROUP BY e.path
ORDER BY visitas DESC, e.path
LIMIT 10;
```
