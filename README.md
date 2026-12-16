# Insurance Application Management System

Secured REST API and web dashboard for insurance applications.
Built with ASP.NET Core (.NET 9) and PostgreSQL.

> Status: work in progress. This README grows with each feature.

## Architecture

Clean Architecture, four layers. Dependencies point inward only.

```
src/
  InsuranceApp.Domain          Entities, enums, business rules (no dependencies)
  InsuranceApp.Application     Use cases, DTOs, validators (depends on Domain)
  InsuranceApp.Infrastructure  EF Core + PostgreSQL, password hashing, tokens
  InsuranceApp.Api             Controllers, auth, Swagger, dashboard (wwwroot)
tests/
  InsuranceApp.UnitTests         Domain and application logic
  InsuranceApp.IntegrationTests  API tests against a real PostgreSQL (Testcontainers)
```

## Prerequisites

- .NET SDK 9.0
- PostgreSQL 14 or newer, or Docker Desktop

## Run with Docker Compose

```powershell
Copy-Item .env.example .env
# Edit .env: set POSTGRES_PASSWORD and JWT_SIGNING_KEY (at least 32 characters)
docker compose up --build
```

- Swagger: http://localhost:8080/swagger
- Dashboard: http://localhost:8080/
- Health: http://localhost:8080/health

The database schema is created on startup (EF Core migrations).
Change settings in `.env` and restart the containers. No image rebuild is needed.

## Run locally (without Docker for the API)

1. Start PostgreSQL (for example `docker compose up db`).
2. Store the secrets with user-secrets. They stay outside the repository:

   ```powershell
   dotnet user-secrets --project src/InsuranceApp.Api set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=insurance;Username=insurance;Password=<your-password>"
   dotnet user-secrets --project src/InsuranceApp.Api set "Jwt:SigningKey" "<random secret, at least 32 characters>"
   ```

3. Run the API:

   ```powershell
   dotnet run --project src/InsuranceApp.Api
   ```

   Swagger: http://localhost:5041/swagger

## Configuration

| Key | Environment variable | Default | Notes |
|-----|----------------------|---------|-------|
| `ConnectionStrings:Default` | `ConnectionStrings__Default` | none | Required |
| `Jwt:SigningKey` | `Jwt__SigningKey` | none | Required, at least 32 bytes. The app refuses to start without it. |
| `Jwt:Issuer` / `Jwt:Audience` | `Jwt__Issuer` / `Jwt__Audience` | `InsuranceApp` / `InsuranceApp.Clients` | |
| `Jwt:AccessTokenMinutes` | `Jwt__AccessTokenMinutes` | 15 | |
| `Jwt:RefreshTokenDays` | `Jwt__RefreshTokenDays` | 7 | |
| `RateLimiting:Auth:PermitLimit` | `RateLimiting__Auth__PermitLimit` | 5 | Requests per IP per window on auth endpoints |
| `Database:MigrateOnStartup` | `Database__MigrateOnStartup` | false (true in Development/Staging) | |
| `Swagger:Enabled` | `Swagger__Enabled` | false (true in Development/Staging) | |

Environments: `Development`, `Staging`, `Production` (`appsettings.{Environment}.json`).

## Database migrations

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/InsuranceApp.Infrastructure --startup-project src/InsuranceApp.Api --output-dir Persistence/Migrations
dotnet ef migrations script --idempotent --project src/InsuranceApp.Infrastructure --startup-project src/InsuranceApp.Api -o db/schema.sql
```

## Tests

```powershell
dotnet test
```

Integration tests need Docker running (Testcontainers starts PostgreSQL).

## Design decisions

The specification leaves some points open. These are the choices made here:

- **Status transitions:** `Submitted -> Underwriting | Rejected`, `Underwriting -> Approved | Rejected`. `Approved` and `Rejected` are final. Any other change returns HTTP 400.
- **Refresh tokens:** opaque random values. Only a SHA-256 hash is stored. Each use rotates the token. Reuse of a rotated token revokes all tokens of that user.
- **Usernames:** unique without regard to case, through a `normalized_username` column with a unique index.
- **Images:** stored as `bytea` in PostgreSQL, as the specification requires.
