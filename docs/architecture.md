# Architecture

![High-level architecture](architecture.svg)

## Layers

The solution follows Clean Architecture. Each layer is a project, and references point inward only.

```mermaid
flowchart LR
    Api[InsuranceApp.Api<br/>controllers, pipeline, Swagger, wwwroot]
    App[InsuranceApp.Application<br/>services, validators, ports]
    Dom[InsuranceApp.Domain<br/>entities, rules]
    Inf[InsuranceApp.Infrastructure<br/>EF Core, JWT, hashing]
    Api --> App
    Api --> Inf
    Inf --> App
    App --> Dom
```

| Project | Responsibility | Depends on |
|---------|----------------|------------|
| `InsuranceApp.Domain` | Entities (`InsuranceApplication`, `ApplicationImage`, `User`, `RefreshToken`) and their rules, such as allowed status transitions and refresh-token revocation. | nothing |
| `InsuranceApp.Application` | Use cases (`AuthService`, `ApplicationService`, `ImageService`, `DashboardService`), FluentValidation validators, DTOs, the `Result`/`Error` type, and ports (`IAppDbContext`, `ITokenService`, `IPasswordHasher`, `ILoginAttemptTracker`). | Domain |
| `InsuranceApp.Infrastructure` | Adapters for the ports: `AppDbContext` (EF Core + Npgsql, snake_case names, migrations), `JwtTokenService`, `PasswordHasher` (PBKDF2), failed-login tracker, database initializer (migrations and admin seed). | Application |
| `InsuranceApp.Api` | HTTP pipeline, controllers, authentication and authorization, rate limiting, ProblemDetails mapping, Swagger, and the static dashboard in `wwwroot`. Composition root (`Program.cs`). | Application, Infrastructure |

Services return `Result<T>` instead of throwing for expected failures (validation, not found, conflict).
Controllers turn an `Error` into an RFC 7807 response with `ResultExtensions.ToProblem`.
Unexpected exceptions go to `GlobalExceptionHandler`, which logs them and returns a ProblemDetails 500 without internal details.

## Request pipeline

```mermaid
flowchart LR
    R[Request] --> E[Exception handler] --> S[Serilog request log] --> F[Static files]
    F --> RL[Rate limiter] --> AN[JWT authentication] --> AZ[Authorization] --> C[Controller]
    C --> SV[Application service] --> DB[(PostgreSQL)]
```

## Authentication flow

```mermaid
sequenceDiagram
    autonumber
    actor C as Client
    participant A as AuthController
    participant S as AuthService
    participant D as PostgreSQL

    C->>A: POST /api/auth/login {username, password}
    A->>S: LoginAsync
    S->>D: find user by normalized username
    S->>S: verify PBKDF2 hash (dummy hash when user is unknown)
    S->>D: insert refresh token (SHA-256 hash only)
    A-->>C: 200 {accessToken (15 min JWT), refreshToken (7 days, opaque)}

    C->>A: GET /api/applications (Authorization: Bearer access token)
    Note over A: JwtBearer validates issuer, audience,<br/>signature, lifetime, alg and typ=at+jwt

    C->>A: POST /api/auth/refresh {refreshToken}
    A->>S: RefreshAsync
    S->>D: find token by hash
    alt active token
        S->>D: revoke old (replaced_by = new id), insert new
        A-->>C: 200 new access token + new refresh token
    else rotated token used again
        S->>D: revoke every active token of the user
        A-->>C: 401
    else unknown, expired or logged out
        A-->>C: 401
    end
```

## Image upload flow

```mermaid
sequenceDiagram
    actor C as Client
    participant I as ImagesController
    participant S as ImageService
    participant D as PostgreSQL

    C->>I: POST /api/applications/{id}/images (multipart, field "file")
    Note over I: Content-Length over limit → 413 before the body is read
    I->>S: UploadAsync
    S->>D: application exists?
    alt not found
        I-->>C: 404
    else found
        S->>S: size ≤ 5 MB, extension allowed,<br/>magic bytes = JPEG or PNG, extension matches content
        S->>D: insert row with image_data (bytea)
        I-->>C: 201 metadata
    end
```

## Data model

```mermaid
erDiagram
    insurance_applications ||--o{ application_images : "has (cascade delete)"
    users ||--o{ refresh_tokens : "owns (cascade delete)"

    insurance_applications {
        uuid id PK
        varchar application_number UK
        varchar customer_name
        varchar product_code
        numeric premium "18,2"
        varchar status "Submitted | Underwriting | Approved | Rejected"
        timestamptz created_at
        timestamptz updated_at
    }
    application_images {
        uuid id PK
        uuid application_id FK
        varchar file_name
        varchar content_type
        bigint file_size
        bytea image_data
        timestamptz created_at
    }
    users {
        uuid id PK
        varchar username
        varchar normalized_username UK
        varchar password_hash
        varchar role "User | Admin"
        timestamptz created_at
    }
    refresh_tokens {
        uuid id PK
        uuid user_id FK
        varchar token_hash UK
        timestamptz expires_at
        timestamptz created_at
        timestamptz revoked_at
        uuid replaced_by_token_id
    }
```

Indexes: unique `application_number`, `(status, created_at)` and `created_at` for the paginated list,
`application_id` on images, unique `normalized_username`, unique `token_hash`, `user_id` on refresh tokens.

## Deployment

```mermaid
flowchart LR
    subgraph compose[docker compose]
        api[api container<br/>ASP.NET Core :8080]
        db[(db container<br/>postgres:17-alpine)]
        vol[(volume pgdata)]
    end
    env[.env<br/>secrets and settings] -.-> api
    env -.-> db
    api -->|Npgsql| db
    db --- vol
    user[Browser / API client] -->|http://localhost:8080| api
```

The API applies migrations at startup (`Database__MigrateOnStartup=true`) and creates the admin account from
`ADMIN_USERNAME` / `ADMIN_PASSWORD`. All settings come from environment variables, so they change without rebuilding the image.
