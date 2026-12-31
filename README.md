# Certus: backend en C#

API de recursos humanos en ASP.NET Core: usuarios, empleados, organización, roles, calendario y vacaciones.

| Documento | Para qué |
|---|---|
| [Arquitectura](docs/arquitectura.md) | Capas, dependencias entre módulos, datos, piezas compartidas y decisiones |
| [Flujos](docs/flujos.md) | Qué pasa en una petición, al entrar, al guardar y en vacaciones |
| [Módulos](docs/modulos.md) | Endpoints, reglas, permisos y tablas de cada módulo |
| [Pendientes](docs/pendientes.md) | Lo que falta, decisiones por tomar y limitaciones |
| [Salida a producción](docs/despliegue.md) | Instalación, proxy, comprobaciones, respaldos y vuelta atrás |
| [Migración desde FastAPI](docs/migracion-csharp.md) | Cómo se hizo, el contrato y las diferencias aceptadas |
| [`AGENTS.md`](AGENTS.md) | Reglas de trabajo |

## Uso

Solo necesitas Docker. El SDK de .NET corre en un contenedor.

```powershell
Copy-Item .env.example .env                  # y cambia la clave
docker compose up --build -d                 # SQL Server, la migración de la base y la API
docker compose run --rm -e PERMITIR_DATOS_PRUEBA=1 api sembrar-prueba   # cuentas ficticias, una sola vez
docker compose run --rm sdk dotnet test      # pruebas rápidas
docker compose --profile contrato build      # todas las pruebas, en una base aparte
docker compose run --rm contrato
docker compose --profile contrato rm -sf contrato-api contrato-base
docker compose down                          # detener; conserva la base
```

## Base de datos

Los comandos van en la misma imagen que la API:

```powershell
docker compose run --rm api migrar               # crea o actualiza el esquema
docker compose run --rm -it api crear-primer-rh  # primera persona de RH en una base nueva
```

Si `migrar` avisa que la base la creó Alembic, el sistema de migraciones del backend anterior, respáldala y ejecuta en ella
`scripts/adoptar-esquema.sql`, una sola vez.

Para cambiar el esquema, edita la configuración en `Infrastructure` y genera la migración:

```powershell
docker compose run --rm sdk sh -c "dotnet tool restore && dotnet ef migrations add <Nombre> --project src/Certus.Api -o Shared/Migraciones"
```

## Direcciones

La API responde en `http://localhost:8080/api/v1` y se documenta en `http://localhost:8080/docs` (Swagger UI, solo en
desarrollo).

## Cuentas de prueba

Las crea `sembrar-prueba`, con la contraseña `Prueba1234`. **Nunca deben existir en producción.**

| Correo | Rol |
|---|---|
| `soporte@prueba.certus.mx`, `desarrollo@prueba.certus.mx` | `EMPLEADO` |
| `coord.soporte@prueba.certus.mx`, `coord.desarrollo@prueba.certus.mx` | `COORDINADOR` |
| `gerente.it@prueba.certus.mx` | `GERENTE` de Soporte y Desarrollo |
| `direccion@prueba.certus.mx` | `GERENCIA_GENERAL` |
| `rh@prueba.certus.mx` | `RH` |
| `gerente.rh@prueba.certus.mx` | `RH`, a cargo del departamento |

## Estado

Todos los módulos los atiende esta API: `auditoria`, `auth`, `calendario`, `empleados`, `organizacion`, `perfiles`, `roles`,
`usuarios` y `vacaciones`.
