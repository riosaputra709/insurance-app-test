# Insurance Application Management System

Secured REST API and web dashboard for insurance applications.
Built with ASP.NET Core (.NET 9) and PostgreSQL.

## Architecture

![Architecture](docs/architecture.svg)

Clean Architecture, four layers. Dependencies point inward only.
Details, request flows (login, refresh, image upload), data model and deployment: [docs/architecture.md](docs/architecture.md).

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
   dotnet user-secrets --project src/InsuranceApp.Api set "Seed:AdminUsername" "admin"
   dotnet user-secrets --project src/InsuranceApp.Api set "Seed:AdminPassword" "<admin password>"
   ```

3. Run the API:

   ```powershell
   dotnet run --project src/InsuranceApp.Api
   ```

   Swagger: http://localhost:5041/swagger

## Dashboard

Open http://localhost:5041/ (or http://localhost:8080/ with Docker Compose). No login is needed.

- Summary cards: total, Submitted, Underwriting, Approved, Rejected (zeros when there is no data).
- Table: Application Number, Customer Name, Product Code, Premium, Status, Created Date.
- Status filter, page size (10/20/50/100), page navigation, Created Date sort (newest first by default).
- Loading indicator, error message with "Try again", and an empty-result message.
- Responsive: cards stack and the table scrolls horizontally on small screens.
- Filter, page, page size and sort are kept in the URL, so a view can be bookmarked or reloaded.

The page is plain HTML, CSS and JavaScript in `src/InsuranceApp.Api/wwwroot`, served by the API itself.
All data comes from `/api/dashboard/*`; nothing is hardcoded.

## Reviewer login

On first start the API creates an admin account from `Seed:AdminUsername` and `Seed:AdminPassword`
(`ADMIN_USERNAME` / `ADMIN_PASSWORD` in `.env`). Nothing is created when they are empty.

1. Open Swagger and call `POST /api/auth/login` with the admin credentials.
2. Copy `accessToken` from the response.
3. Click **Authorize** and paste the token.
4. When it expires (15 minutes), call `POST /api/auth/refresh` with the `refreshToken`.

New accounts from `POST /api/auth/register` get the `User` role.

## API endpoints

| No. | Method | Endpoint | Access | Success | Errors |
|-----|--------|----------|--------|---------|--------|
| 1 | POST | `/api/auth/register` | Public | 201 | 400, 409, 429 |
| 2 | POST | `/api/auth/login` | Public | 200 | 400, 401, 429 |
| 3 | POST | `/api/auth/refresh` | Refresh token | 200 | 400, 401, 429 |
| 4 | POST | `/api/auth/logout` | Access token | 204 | 400, 401 |
| 5 | POST | `/api/applications` | Access token | 201 | 400, 401, 409 |
| 6 | GET | `/api/applications` | Access token | 200 | 400, 401 |
| 7 | GET | `/api/applications/{id}` | Access token | 200 | 401, 404 |
| 8 | PUT | `/api/applications/{id}` | Access token | 200 | 400, 401, 404, 409 |
| 9 | DELETE | `/api/applications/{id}` | Access token | 204 | 401, 404 |
| 10 | POST | `/api/applications/{id}/images` | Access token | 201 | 400, 401, 404, 413 |
| 11 | GET | `/api/applications/{id}/images` | Access token | 200 | 401, 404 |
| 12 | GET | `/api/images/{imageId}` | Access token | 200 (image bytes) | 401, 404 |
| 13 | DELETE | `/api/images/{imageId}` | Access token | 204 | 401, 404 |
| – | GET | `/api/dashboard/summary` | Anonymous or Admin | 200 | 403 (signed-in non-admin) |
| – | GET | `/api/dashboard/applications` | Anonymous or Admin | 200 | 400, 403 (signed-in non-admin) |

`GET /api/applications` query parameters: `page` (default 1), `pageSize` (1–100, default 10),
`status` (`Submitted`, `Underwriting`, `Approved`, `Rejected`), `sort` (`createdAt desc` default, or `createdAt asc`).
Response: `{ "data": [...], "page": 1, "pageSize": 10, "totalCount": 25, "totalPages": 3 }`.

Image upload: `multipart/form-data` with the file in the field `file`. Example:

```powershell
curl.exe -H "Authorization: Bearer <token>" -F "file=@ktp.jpg" http://localhost:5041/api/applications/<id>/images
```

All errors use RFC 7807 ProblemDetails. Validation errors have an `errors` object keyed by field name.

## Configuration

| Key | Environment variable | Default | Notes |
|-----|----------------------|---------|-------|
| `ConnectionStrings:Default` | `ConnectionStrings__Default` | none | Required |
| `Jwt:SigningKey` | `Jwt__SigningKey` | none | Required, at least 32 bytes. The app refuses to start without it. |
| `Jwt:Issuer` / `Jwt:Audience` | `Jwt__Issuer` / `Jwt__Audience` | `InsuranceApp` / `InsuranceApp.Clients` | |
| `Jwt:AccessTokenMinutes` | `Jwt__AccessTokenMinutes` | 15 | |
| `Jwt:RefreshTokenDays` | `Jwt__RefreshTokenDays` | 7 | |
| `RateLimiting:Auth:PermitLimit` | `RateLimiting__Auth__PermitLimit` | 5 | Register and refresh requests per IP per minute |
| `Security:LoginProtection:MaxFailedAttempts` | `Security__LoginProtection__MaxFailedAttempts` | 5 | Failed logins per IP before HTTP 429 |
| `Security:LoginProtection:WindowSeconds` | `Security__LoginProtection__WindowSeconds` | 900 | |
| `Seed:AdminUsername` / `Seed:AdminPassword` | `Seed__AdminUsername` / `Seed__AdminPassword` | empty | Admin account created on first start |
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
- **Refresh tokens:** opaque random values (512 bits). Only a SHA-256 hash is stored. Each use rotates the token. Reuse of a rotated token revokes all tokens of that user. Two parallel refreshes of one token cannot both succeed (optimistic concurrency on `xmin`).
- **`/api/auth/refresh` needs no access token.** The endpoint table lists it as "Access token", but a client refreshes because its access token has expired. The refresh token itself is the credential.
- **`/api/auth/logout` needs an access token** and revokes the refresh token only when it belongs to the caller. It always returns 204 (idempotent).
- **Access tokens:** JWT, HMAC-SHA256, `typ: at+jwt`. Issuer, audience, signature, lifetime, algorithm and type are all validated, so a refresh token or another JWT is refused.
- **Passwords:** PBKDF2-HMAC-SHA512, 100,000 iterations, random salt (ASP.NET Core Identity hasher). bcrypt was not used because it ignores bytes after 72, and the policy allows 128 characters.
- **Login errors:** unknown user and wrong password return the same 401 message, and an unknown user still costs one full hash check, so timing does not reveal valid usernames.
- **Brute-force protection:** register and refresh use a fixed-window rate limit per IP. Login counts failed attempts per IP and returns 429 after the limit. The counter is in memory; with several API instances it should move to Redis.
- **Application IDs:** a value that is not a UUID (for example `/api/applications/999`) does not match the route and returns 404.
- **Update order:** a missing application returns 404 before the body is validated. Invalid data or an invalid status change returns 400 and changes nothing.
- **Duplicate application numbers:** checked before saving (409). The unique index also catches two requests that race; that case also returns 409.
- **Paging:** rows with the same `created_at` are ordered by `id`, so pages never overlap.
- **Dashboard access (hybrid):** the specification says the dashboard needs no login (section 5), and also that a newly registered user gets 403 on `/api/dashboard/summary` (section 1.1). Both hold here: a request **without** a token is allowed (the public dashboard), a request with an **Admin** token is allowed, and a request with any other signed-in user's token gets 403. The dashboard has its own read-only list endpoint, `/api/dashboard/applications`, because `/api/applications` needs a token.
- **Usernames:** unique without regard to case, through a `normalized_username` column with a unique index.
- **Images:** stored as `bytea` in PostgreSQL, as the specification requires, with file name, content type, size and upload time.
- **Image type check:** the type comes from the file content (JPEG `FF D8 FF`, PNG `89 50 4E 47 0D 0A 1A 0A`), not from the client's Content-Type. The extension must be `.jpg`, `.jpeg` or `.png` and must match the content; a PNG named `.jpg` is refused.
- **Image size:** files over 5 MB return 413. Requests whose Content-Length is over the limit are refused with 413 before the body is read. The real byte count is checked too, so a wrong declared length cannot get past the limit.
- **Image list** returns metadata only; the `bytea` column is not read. Image content is served with `X-Content-Type-Options: nosniff` and the sanitized original file name.
- **Deleting an application** deletes its images (`ON DELETE CASCADE`).
