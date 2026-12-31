# Salida a producción

Guía para instalar, comprobar, respaldar y revertir la API. Las secciones 1 a 3 se ensayaron el 30 de diciembre de 2026 en
contenedores locales, con datos ficticios y certificados de prueba. **No sustituye el ensayo en un servidor igual al de producción.**

Cambia `rh.example.com`, `sql.example.com` y todo lo que está entre `<>`. No guardes contraseñas ni certificados en git.

## Antes de empezar

- [ ] Servidor de SQL Server con edición con licencia para producción; Developer no la tiene.
- [ ] Dominio, y certificados para la API y para SQL Server.
- [ ] Contraseñas expuestas en el historial de git del backend anterior cambiadas.
- [ ] Datos reales validados por RH: empleados, roles, jefaturas y saldos.
- [ ] Persona responsable de los respaldos y de atender las alertas.

## 1. Base de datos

La API no usa `sa`. `certus_migra` cambia tablas y solo se usa al desplegar; `certus_app` solo lee y escribe datos.

```sql
CREATE DATABASE certus;
GO
ALTER DATABASE certus SET RECOVERY FULL;
CREATE LOGIN certus_migra WITH PASSWORD = '<clave-1>', DEFAULT_DATABASE = certus;
CREATE LOGIN certus_app WITH PASSWORD = '<clave-2>', DEFAULT_DATABASE = certus;
GO
USE certus;
CREATE USER certus_migra FOR LOGIN certus_migra;
ALTER ROLE db_owner ADD MEMBER certus_migra;
CREATE USER certus_app FOR LOGIN certus_app;
ALTER ROLE db_datareader ADD MEMBER certus_app;
ALTER ROLE db_datawriter ADD MEMBER certus_app;
```

La conexión siempre se cifra y comprueba que el servidor sea el auténtico: rechaza un certificado de otra CA y uno con otro
nombre. No uses `TrustServerCertificate=true`, que quita esa comprobación. Si el certificado de SQL Server lo emite una CA propia,
guárdala en `/etc/certus/ca.pem` e indícala con `SSL_CERT_FILE`; con una CA pública, quita esa variable y el volumen.

**Si la base la creó Alembic**, respáldala y ejecuta en ella `scripts/adoptar-esquema.sql`, una sola vez, con `certus_migra`. Sin
eso, `migrar` se niega a continuar.

## 2. API

`compose.yaml` es solo para desarrollo. Guarda dos archivos de variables fuera del repositorio, legibles solo por quien despliega:
`app.env`, con estas líneas, y `migra.env`, igual pero con `certus_migra`. Si la contraseña lleva `;`, `=` o comillas, enciérrala
entre comillas dobles dentro de la cadena de conexión.

```ini
ConnectionStrings__Certus=Server=sql.example.com,1433;Database=certus;User Id=certus_app;Password=<clave-2>
CORS_ORIGINS=https://rh.example.com
PROXIES_CONFIABLES=<ip-del-proxy>/32
SSL_CERT_FILE=/etc/certus/ca.pem
```

```bash
docker build -t certus-api:<version> .

# 1. Migrar, con certus_migra
docker run --rm --env-file migra.env -v /etc/certus:/etc/certus:ro certus-api:<version> migrar

# 2. Solo en una base nueva: primera persona de RH
docker run -it --rm --env-file app.env -v /etc/certus:/etc/certus:ro certus-api:<version> crear-primer-rh

# 3. Servir
docker run -d --name certus-api --restart unless-stopped --env-file app.env -v /etc/certus:/etc/certus:ro \
  -p 127.0.0.1:8080:8080 certus-api:<version>
```

- La API no migra al arrancar, y `certus_app` no tiene permiso para hacerlo.
- **No definas `ASPNETCORE_ENVIRONMENT`:** sin ella, la API corre en modo de producción y no publica `/docs`.
- `<ip-del-proxy>` es la IP con la que el proxy llega a la API; con Docker suele ser la de la red del contenedor. Si falta o es
  incorrecta, la auditoría guarda la IP del proxy en lugar de la del usuario.
- El puerto 8080 no debe ser accesible desde fuera del servidor.

## 3. Proxy

El proxy aporta HTTPS, HSTS, el nombre de host permitido, el tamaño máximo y el límite de accesos por IP. Con nginx:

```nginx
# Varias personas de una oficina comparten IP: ajusta el número a cuántas entran a la vez.
limit_req_zone $binary_remote_addr zone=acceso:10m rate=20r/m;
limit_req_status 429;

server {                       # cualquier otro nombre de host
    listen 443 ssl default_server;
    ssl_reject_handshake on;
}
server {
    listen 80 default_server;
    return 301 https://rh.example.com$request_uri;
}
server {
    listen 443 ssl;
    server_name rh.example.com;
    ssl_certificate     /etc/nginx/certs/rh.pem;
    ssl_certificate_key /etc/nginx/certs/rh.key;
    ssl_protocols TLSv1.2 TLSv1.3;
    server_tokens off;
    client_max_body_size 1m;
    add_header Strict-Transport-Security "max-age=31536000" always;

    location /api/v1/auth/login {
        limit_req zone=acceso burst=10 nodelay;
        proxy_pass http://127.0.0.1:8080;
        include /etc/nginx/certus_proxy.conf;
    }
    location /api/v1/ {
        proxy_pass http://127.0.0.1:8080;
        include /etc/nginx/certus_proxy.conf;
    }
    location / { return 404; }  # o los archivos del frontend
}
```

`/etc/nginx/certus_proxy.conf`:

```nginx
proxy_set_header Host $host;
proxy_set_header X-Forwarded-Proto $scheme;
proxy_set_header X-Forwarded-For $remote_addr;  # reemplaza la que mande el cliente
```

## 4. Comprobar antes de abrir

| Prueba | Resultado esperado |
|---|---|
| `GET /api/v1/health/ready` | 200; 503 con la base detenida |
| `http://` | 301 a `https://` |
| Otro nombre de host por HTTPS | Conexión rechazada |
| `/docs/index.html` y `/openapi/v1.json`, también directo al puerto 8080 | 404 |
| `GET /api/v1/empleados/` sin token o con uno inventado | 401 |
| `Origin` ajeno | Sin `Access-Control-Allow-Origin` |
| Cuerpo de 2 MB | 413 |
| Seis contraseñas incorrectas con el mismo correo | Cinco 401 y un 429 |
| Muchos correos distintos desde una IP | 429 del proxy |
| Empleado que pide `/usuarios/` | 403 |
| Empleado que pide `/empleados/` | Solo su propio registro |
| Empleado dado de baja con la sesión abierta | 401, y ya no puede entrar |
| Token después de cerrar sesión | 401 |
| Columna `ip` de `auditoria` | La IP del usuario, aunque envíe un `X-Forwarded-For` falso |
| `CREATE TABLE` con `certus_app` | Denegado |

Borra después los datos ficticios o, mejor, crea de nuevo la base. Con los datos reales cargados, revisa quién quedaría fuera y
si se coló alguna cuenta de prueba:

```sql
SELECT e.codigo, e.estatus, u.email
FROM usuarios u LEFT JOIN empleados e ON e.id = u.id_empleado
WHERE e.estatus IS NULL OR e.estatus <> 'A' OR u.estatus <> 'A' OR u.email LIKE '%@prueba.certus.mx';
```

## 5. Respaldos

Uno completo cada día, el log cada 15 minutos y una copia fuera del servidor. Los respaldos contienen datos personales:
guárdalos cifrados y con acceso limitado.

```sql
BACKUP DATABASE certus TO DISK = '<ruta>/certus.bak' WITH CHECKSUM, COMPRESSION, INIT;
BACKUP LOG certus TO DISK = '<ruta>/certus_1.trn' WITH CHECKSUM, INIT;
```

Usa un nombre distinto en cada respaldo, porque `INIT` reemplaza el archivo. Un respaldo solo cuenta si se ha restaurado. Pruébalo
cada mes en **otra** base:

```sql
RESTORE DATABASE certus_prueba FROM DISK = '<ruta>/certus.bak' WITH CHECKSUM, NORECOVERY,
  MOVE 'certus' TO '<datos>/certus_prueba.mdf', MOVE 'certus_log' TO '<datos>/certus_prueba.ldf';
RESTORE LOG certus_prueba FROM DISK = '<ruta>/certus_1.trn' WITH CHECKSUM, RECOVERY;
DBCC CHECKDB(certus_prueba) WITH NO_INFOMSGS;
```

Si restauras en otro servidor, crea los inicios de sesión y vuelve a ligarlos: `ALTER USER certus_app WITH LOGIN = certus_app;`, y
lo mismo con `certus_migra`.

## 6. Volver atrás

Antes de cada despliegue: anota la versión en uso, conserva su imagen y haz un respaldo completo.

1. Detén la API.
2. Si el despliegue migró la base, reviértela con un script de SQL generado con el código de la versión nueva, que es la que conoce
   la migración, y ejecútalo con `certus_migra`:

   ```bash
   dotnet ef migrations script <migracion-nueva> <migracion-anterior> --project src/Certus.Api -o revertir.sql
   ```
3. Arranca la imagen anterior y comprueba `/api/v1/health/ready` y un inicio de sesión.

**No arranques una imagen anterior a la migración `BorradoLogico` sin revertirla:** no conoce `estatus` y trataría como activo lo borrado,
incluidos los roles quitados. Al revertirla, lo borrado se elimina definitivamente.

Lee antes el script: si borra tablas o columnas, se pierden sus datos. En ese caso, o si los datos quedaron dañados, restaura el
respaldo. Se pierde lo capturado desde el último respaldo de log.

**Volver al backend en Python** ya no es posible: la migración `Horarios` agregó tablas que no conoce.

## 7. Apertura gradual

1. Empieza con RH y un departamento durante una semana.
2. Vigila `/api/v1/health/ready` cada minuto y las respuestas 5xx del log del proxy; avisa a la persona responsable.
3. Revisa cada día los accesos fallidos:

   ```sql
   SELECT ip, COUNT(*) AS fallos FROM auditoria
   WHERE accion = 'acceso.fallido' AND fecha > DATEADD(day, -1, SYSDATETIMEOFFSET())
   GROUP BY ip ORDER BY fallos DESC;
   ```
4. Abre al resto cuando pase una semana sin errores 5xx y RH confirme los saldos.
