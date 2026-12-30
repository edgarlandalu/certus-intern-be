# Certus: backend en C#

API de ASP.NET Core que sustituirá por módulos a `certus-intern-backend`. Lo que aún no tiene lo reenvía a FastAPI. Las
fases están en el [plan de migración](docs/migracion-csharp.md) y las reglas de trabajo, en [`AGENTS.md`](AGENTS.md).

## Uso

Solo necesitas Docker y el proyecto `certus-intern-backend` en una carpeta hermana. El SDK de .NET corre en un contenedor.

```powershell
Copy-Item .env.example .env                  # y cambia la clave
docker compose up --build -d                 # SQL Server, FastAPI y la API de C#
docker compose exec -e PERMITIR_DATOS_PRUEBA=1 fastapi python -m scripts.seed_vacaciones   # cuentas ficticias, una sola vez
docker compose run --rm sdk dotnet test      # pruebas
docker compose --profile contrato build      # pruebas de contrato contra Python y C#, en una base aparte
docker compose run --rm contrato
docker compose --profile contrato rm -sf contrato-api contrato-fastapi contrato-base
docker compose down                          # detener; conserva la base
```

La API responde en `http://localhost:8080/api/v1` y se documenta en `http://localhost:8080/docs` (Swagger UI, solo en
desarrollo). Arriba a la derecha se elige entre los endpoints de C# y los de FastAPI. Su base es independiente de la de `certus-intern-backend`; las
cuentas de prueba están en el README de ese proyecto.

## Estado de los módulos

| Módulo | Lo atiende | Código en C# |
|---|---|---|
| `calendario`, `organizacion`, `perfiles`, `empleados` | C# | Completo |
| `auth` | FastAPI | Parcial: solo valida la sesión |
| `roles` | FastAPI | Parcial: comprueba permisos, resuelve el alcance y protege al último RH |
| `auditoria` | FastAPI | Parcial: solo registra las acciones de jefaturas y empleados |
| `usuarios` | FastAPI | Parcial: solo las columnas que usan los anteriores |
| `vacaciones` | FastAPI | Sin empezar |

`MODULOS_ACTIVOS` indica qué atiende C#. Para devolver un módulo a FastAPI, agrega a `.env` la lista sin él,
como `MODULOS_ACTIVOS=calendario`, y ejecuta `docker compose up -d api`.
