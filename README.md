# Reunearme Backend

**Reunearme** backend built with **.NET 10** following a **Modular Monolith** architecture, Domain-Driven Design (DDD) principles, and lightweight in-house CQRS abstractions (no MediatR or AutoMapper, per ADR-0003).

---

## Architecture & Solution Structure

The solution (`EventsWorld.slnx`) is organized into three main areas:

```text
├── Directory.Build.props                # net10.0, nullable enabled, TreatWarningsAsErrors=true
├── Directory.Packages.props             # Central Package Management: every NuGet version, pinned
├── dotnet-tools.json                    # Local tools (dotnet-ef)
├── docker-compose.yml                   # Local PostgreSQL that behaves like Supabase
├── db/                                  # Database bootstrap and local-only scripts
├── .editorconfig                        # Code style and Roslyn analyzer rules
├── EventsWorld.slnx                     # Main solution file
├── src/
│   ├── Bootstrapper/
│   │   └── EventsWorld.Api/             # ASP.NET Core host (Composition Root)
│   ├── Shared/
│   │   ├── EventsWorld.Shared.Kernel/   # Entity, AggregateRoot, DomainEvent, Result/Error, Money, CQRS
│   │   └── EventsWorld.Shared.Infrastructure/ # Persistence (module DbContexts, migrator), UnitOfWork, Outbox, Audit
│   └── Modules/
│       └── <Module>/
│           ├── EventsWorld.Modules.<Module>/           # <Module>Module.cs + Domain, Application, Infrastructure, Api
│           └── EventsWorld.Modules.<Module>.Contracts/ # Public cross-module contracts
└── tests/
    ├── EventsWorld.ArchitectureTests/   # Module boundary enforcement (NetArchTest)
    ├── EventsWorld.UnitTests/           # Domain & Shared Kernel unit tests
    └── EventsWorld.IntegrationTests/    # WebApplicationFactory integration tests
```

### Registered Modules
* `Accounts`
* `Events`
* `Registrations`
* `Payments`
* `Files`
* `Notifications`
* `Audit`
* `Legal`

### Module Boundary Rules
1. **Cross-module isolation:** A module must never reference another module's implementation project; cross-module communication is allowed exclusively through `*.Contracts` projects.
2. **Domain purity:** No `Domain` namespace (nor `Shared.Kernel`) may reference Entity Framework Core, ASP.NET Core, or another module.
3. **Layers:** `Api → Application → Domain ← Infrastructure`. `Domain` depends on no other layer (nor on `Shared.Infrastructure`), and `Application` does not depend on `Infrastructure` or `Api`.
4. **Minimal visibility:** Types inside `EventsWorld.Modules.<Module>` are `internal` unless they belong to `Api` or `*.Contracts`. Exceptions: the module's composition root `<Module>Module` and the EF Core migrations, which are generated as public classes.
5. **Explicit registration:** Every module exposes `Add<Module>Module(IServiceCollection, IConfiguration)` in `<Module>Module.cs`, at the root of the module project, and is registered in `src/Bootstrapper/EventsWorld.Api/Program.cs`.

---

## Prerequisites

* [.NET 10 SDK](https://dotnet.microsoft.com/download) (`10.0.x` or later).
* [Docker](https://www.docker.com/) running: the local database and the integration tests use PostgreSQL 17 in a container.
* Local tools: `dotnet tool restore` (installs `dotnet-ef`, pinned in `dotnet-tools.json`).

---

## Build

The solution treats all compiler and analyzer warnings as errors (`TreatWarningsAsErrors = true`). To restore dependencies and build the entire solution:

```bash
dotnet restore EventsWorld.slnx
dotnet build EventsWorld.slnx
```

---

## Run

To run the API host (`EventsWorld.Api`) locally:

```bash
dotnet run --project src/Bootstrapper/EventsWorld.Api/EventsWorld.Api.csproj
```

Available endpoints on startup (`http://localhost:5037`):
* **Liveness:** `GET /health/live` (the process answers)
* **Readiness:** `GET /health/ready` (PostgreSQL answers within 5 s; 503 otherwise)
* **OpenAPI document (Development):** `GET /openapi/v1.json`
* **Scalar UI (Development):** `GET /scalar/v1`
* **API routes:** `/api/v1/public`, `/participant`, `/me`, `/events/{eventId}`, `/admin`

---

## Configuration per Environment

Set these in each environment (environment variables use `__`, e.g. `Cors__AllowedOrigins__0`):

| Key | Default | Set it to |
|---|---|---|
| `Cors:AllowedOrigins` | none (`http://localhost:4200` in development) | The frontend origins of the environment. Without them, browsers cannot call the API. |
| `ForwardedHeaders:KnownProxies` / `ForwardedHeaders:KnownNetworks` | none | The IPs (or CIDR ranges) of the hosting proxy. Without them, every client shares the proxy's IP and therefore the same rate limit. |
| `RateLimiting:AnonymousPermitLimit` / `RateLimiting:AnonymousWindowSeconds` | 60 requests / 60 s | The per-IP limit on `/api/v1/public` and `/api/v1/participant`. Exceeding it returns 429 with `Retry-After`. |
| `Auth:Supabase:Url` | none (required outside development) | The Supabase project URL (`https://<project-ref>.supabase.co`). User tokens are validated with its public keys (`/auth/v1/.well-known/jwks.json`), so the project must use an **asymmetric** JWT signing key (ECC or RSA, *Project Settings → JWT Keys*). |
| `Auth:Participant:SigningKeys` | none *(secret, required outside development)* | Base64 keys of at least 32 bytes (`openssl rand -base64 32`) that sign participant tokens. The first one signs; all of them validate. To rotate, put the new key first, keep the old one second for 30 minutes, then remove it. In development a random key is used when none is set. |
| `Auth:Participant:LifetimeMinutes` | `30` | How long a participant token is valid. |
| `Auth:UserAccessCacheSeconds` | `5` s | How long each API instance reuses a user's global role and status before reading the database again. A suspension or role change applies within this time. |
| `Serilog:MinimumLevel` | `Information` (`Warning` for ASP.NET Core and EF Core) | The log levels. |
| `Resend:Provider` | `Resend` (`Smtp` in development) | `Resend` in staging and production; `Smtp` (Mailpit) or `Development` (in-memory log) in local development only. |
| `Resend:ApiKey` | none *(secret)* | The Resend API key (`re_...`), passed as a user secret or environment variable (`Resend__ApiKey`). Required on startup when `Resend:Provider` is `Resend`. |
| `Resend:SenderEmail` / `Resend:SenderName` | `notificaciones@eventsworld.app` / `Reunearme` | The verified sender address and display name. |
| `Resend:SmtpHost` / `Resend:SmtpPort` | `localhost` / `1025` | The local SMTP catcher (Mailpit) used in development when `Resend:Provider` is `Smtp`. |
| `Files:R2:Provider` | `R2` (`InMemory` in development) | `R2` in staging and production, where the API does not start until the six keys below are set. `InMemory` keeps files in memory and only simulates their URLs. |
| `Files:R2:ServiceUrl` | none | `https://<account-id>.r2.cloudflarestorage.com`. |
| `Files:R2:AccessKeyId` / `Files:R2:SecretAccessKey` | none *(secret)* | The R2 API token, limited to the two buckets. |
| `Files:R2:PublicBucket` / `Files:R2:PrivateBucket` | none | Two different buckets: event covers go to the public one; payment QRs, vouchers and refund proofs to the private one. |
| `Files:R2:PublicCdnBaseUrl` | none | The custom domain of the public bucket. |
| `Files:R2:RetentionJobEnabled` | `true` | Runs the daily job that deletes the private files whose retention period has ended. |
| `Notifications:WorkerEnabled` | `true` (`false` in integration tests) | Enables or disables the background outbox and retention workers. |
| `Notifications:OutboxIntervalSeconds` / `Notifications:BatchSize` | `5` s / `25` messages | Polling interval and batch size for the outbox worker. |
| `Notifications:MaxAttempts` / `Notifications:RetentionDays` | `30` attempts / `90` days | Maximum delivery attempts (covering > 24 hours with hourly retries after the fifth attempt) and retention window for processed outbox and email log rows. |

---

## Adding Endpoints to a Module

1. Implement `IApiEndpoints` (`Shared.Infrastructure/Api`) and map the routes into the groups it receives (`Public`, `Participant`, `Me`, `Event`, `Admin`, or `V1` for routes outside them):

   ```csharp
   internal sealed class EventsEndpoints : IApiEndpoints
   {
       public void MapEndpoints(ApiGroups groups)
       {
           groups.Me.MapGet("/events", GetMyEvents);
           groups.V1.MapPost("/events", CreateEvent).WithRequestValidation<CreateEventRequest>();
       }
   }
   ```

2. Register it in the module's `Add<Module>Module`: `services.AddSingleton<IApiEndpoints, EventsEndpoints>();`.
3. Validate the request shape with a FluentValidation `AbstractValidator<T>` in the module and `.WithRequestValidation<T>()` on the endpoint. Validators are registered automatically.
4. Return business errors with `result.ToProblem()` or `error.ToProblem()`. The response is a ProblemDetails with the error `code`, the HTTP status of its `ErrorType` and a `correlationId`.
5. Mark properties that hold personal data with `[SensitiveData]` when their name does not reveal it (names containing `Email`, `Token`, `Password`, `Phone`, `FullName`, `Document`… are already redacted from logs).

### Who can call an endpoint

Every endpoint requires a signed-in user with an active account unless its group says otherwise. A suspended account gets 403 with the code `accounts.suspended`.

| Group | Who | Notes |
|---|---|---|
| `Public` | Anyone | Rate limited per IP. |
| `Participant` | A participant token | Take the registration from `User.GetParticipantRegistrationId()`, never from the route or the body. The personal-link exchange endpoint adds `.AllowAnonymous()`. |
| `Me`, `V1` | Any signed-in user | Inject `ICurrentUser` (Accounts contracts) for the user id, the `EmailVerified` flag and `GetAccessAsync()` (global role and status). A user without a profile is still let in, so the sign-up flow works. |
| `Event` (`/events/{eventId}`) | Members of that event | Add `.RequireEventRole(EventRole.Organizer)` when a lower role is not enough. Pass `allowSuperAdminRead: true` to let a Super Admin read (GET only). Non-members get 403 whether or not the event exists. |
| `Admin` | Super Admin | |

Anonymous endpoints are listed in `AnonymousEndpointsTests`. Adding `.AllowAnonymous()` anywhere else makes that test fail until the new endpoint is added to the list, so it shows up in code review.

The participant token comes from `IParticipantTokenIssuer.Issue(registrationId)` (Shared infrastructure).

---

## Database (PostgreSQL on Supabase)

Decisions: ADR-0002 and `Docs/architecture/database.md`. Each module owns a schema (`accounts`, `events`, `registrations`, `payments`, `files`, `notifications`, `audit`, `legal`), with its own `DbContext` and its own `__EFMigrationsHistory` table inside that schema. The `public` schema stays empty.

| Role | Used by | Can |
|---|---|---|
| `ew_migrator` | The `migrate` command | Owns the schemas, runs DDL (migrations) |
| `ew_app` | The API | Read and write data (DML) in the module schemas. No DDL |
| `anon`, `authenticated` | Supabase Data API | Nothing on our schemas |

### Connection strings

Never stored in the repository or in `appsettings*.json`. Locally use user secrets; elsewhere use environment variables (`ConnectionStrings__Database`, `ConnectionStrings__Migrations`).

| Name | Role | Supabase connection |
|---|---|---|
| `ConnectionStrings:Database` | `ew_app` | Pooler, **transaction mode** (port 6543). The API adds `No Reset On Close=true` and `Max Auto Prepare=0` itself |
| `ConnectionStrings:Migrations` | `ew_migrator` | **Direct or session mode** (port 5432) |

### Local database

```bash
cp .env.example .env            # choose your local passwords
docker compose up -d            # PostgreSQL 17 + Supabase emulation + roles (first start only) + Mailpit (SMTP :1025, UI http://localhost:8025)
dotnet tool restore

dotnet user-secrets --project src/Bootstrapper/EventsWorld.Api set "ConnectionStrings:Migrations" "Host=localhost;Port=5432;Database=eventsworld;Username=ew_migrator;Password=<EW_MIGRATOR_PASSWORD>"
dotnet user-secrets --project src/Bootstrapper/EventsWorld.Api set "ConnectionStrings:Database" "Host=localhost;Port=5432;Database=eventsworld;Username=ew_app;Password=<EW_APP_PASSWORD>"

dotnet run --project src/Bootstrapper/EventsWorld.Api -- migrate
```

The init scripts only run on an empty volume. To start over: `docker compose down -v`.

### Migrations

* **Apply:** `dotnet run --project src/Bootstrapper/EventsWorld.Api -- migrate` (or `dotnet EventsWorld.Api.dll migrate` from the published API). It applies every module's pending migrations as `ew_migrator` and exits. The deployment pipeline runs it before starting the new version.
* **Create** a migration for a module (example: Events):

  ```bash
  dotnet ef migrations add <Name> --context EventsDbContext \
    --project src/Modules/Events/EventsWorld.Modules.Events \
    --startup-project src/Bootstrapper/EventsWorld.Api \
    --output-dir Infrastructure/Persistence/Migrations
  ```

* Grants, triggers, extensions and other things EF Core cannot express go in the migration as raw SQL. Every module's first migration calls `SetUpModuleSchema(...)`, which creates the schema, gives `ew_app` data access to future tables and revokes everything from `anon` and `authenticated`.

### Setting up a Supabase project (once per environment)

1. Create the project in **São Paulo (sa-east-1)**.
2. In the SQL Editor (as `postgres`), run `db/bootstrap/roles-and-privileges.sql`, then set the passwords from the secrets manager:
   `ALTER ROLE ew_migrator PASSWORD '...';` and `ALTER ROLE ew_app PASSWORD '...';`
3. In **Settings → Data API**, do **not** add any of our schemas to "Exposed schemas".
4. Run `migrate` with the direct/session connection string of `ew_migrator`.
5. Give the API the pooler (transaction mode) connection string of `ew_app`.

Never run `db/local/*` on Supabase: those scripts only emulate Supabase locally.

### Append-only tables

The ledger (`payments.ledger_accounts`, `ledger_transactions` and `ledger_entries`) and the audit log (`audit.audit_log`) only accept new rows. PostgreSQL enforces it, whoever connects:

* `ew_app` has no `UPDATE` or `DELETE` permission, and a trigger rejects both (and `TRUNCATE`) even for the owner of the tables. **Never try to fix a row by hand:** a mistake is corrected with a reversal.
* When a transaction is committed, its entries must sum to zero and match the currency, event and registration they belong to. Nobody can add entries to it later.
* A payment can be approved once, an approval can be reverted once, and a reversal needs a reason and the exact opposite amounts.

To record money, a use case in the Payments module calls `ILedger.RecordAsync(...)` with `LedgerTransaction.PaymentApproved(...)` or `LedgerTransaction.Reversal(...)`, and then `IUnitOfWork.CommitAsync()`. Other modules read balances with `IPaymentsModule`. Balances are always computed from the entries.

To record a sensitive action, any module injects `IAuditLog` (`Audit.Contracts`) and calls `Record(action, entity, before, after, reason)` before `IUnitOfWork.CommitAsync()`. Payloads are sanitized to strip secrets and file storage keys; the actor is resolved from `ICurrentUser`, the participant token or `system`.

For another append-only table, call `migrationBuilder.MakeAppendOnly(schema, table)` in the migration that creates it, and add the table to `db/checks/verify-database.sql`.

### Deployment checklist (every environment, every release)

ADR-0002 requires a manual check besides the integration tests, because exposing a schema through the Data API by mistake would publish data. After `migrate`, run `db/checks/verify-database.sql` in the Supabase SQL Editor (or with `psql`). It returns a single table and **every row must show `ok = true`**: schemas owned by `ew_migrator`, one history table per module, no access for `anon`/`authenticated`, data access but no DDL for `ew_app`, a ledger that only accepts new rows, an empty `public` schema and both extensions installed.

The SQL Editor only shows the result of the last statement, which is why the checks are a single query.

Also confirm in **Integrations → Data API** that the Data API is off or that none of our schemas is listed in *Exposed schemas*.

---

## File Storage (Cloudflare R2)

Modules store and read files through `IFilesModule`. Uploads are limited to 5 MB and checked by their real content (JPG or PNG; also PDF for vouchers and refund proofs). Private files open only with a signed URL that lasts 5 minutes. `IFilesModule` does not check who is asking: authorize the user or participant first.

### Local development

Nothing to set up: files stay in memory and their URLs are simulated. To open the images in the browser, start the local S3 server, which comes with both buckets:

```bash
docker compose --profile storage up -d

dotnet user-secrets --project src/Bootstrapper/EventsWorld.Api set "Files:R2:Provider" "R2"
dotnet user-secrets --project src/Bootstrapper/EventsWorld.Api set "Files:R2:ServiceUrl" "http://localhost:7070"
dotnet user-secrets --project src/Bootstrapper/EventsWorld.Api set "Files:R2:AccessKeyId" "ewlocal"
dotnet user-secrets --project src/Bootstrapper/EventsWorld.Api set "Files:R2:SecretAccessKey" "ewlocalsecret"
dotnet user-secrets --project src/Bootstrapper/EventsWorld.Api set "Files:R2:PublicBucket" "ew-public-local"
dotnet user-secrets --project src/Bootstrapper/EventsWorld.Api set "Files:R2:PrivateBucket" "ew-private-local"
dotnet user-secrets --project src/Bootstrapper/EventsWorld.Api set "Files:R2:PublicCdnBaseUrl" "http://localhost:7070/ew-public-local"
```

To go back to memory: `dotnet user-secrets --project src/Bootstrapper/EventsWorld.Api remove "Files:R2:Provider"`.

### Setting up Cloudflare R2 (once per environment)

1. Enable R2 in the Cloudflare account and create two buckets, one public and one private.
2. **Public bucket:** *Settings → Custom Domains → Add*. The domain must belong to the same Cloudflare account. The `r2.dev` address is only for testing.
3. **Private bucket:** do not enable any public access. In *Settings → Object Lifecycle Rules*, add one rule for the prefix `vouchers/` and another for `refund-proofs/` that delete objects after **1860 days**. The API deletes them after 5 years; the rules are a safety net and must not run earlier.
4. *R2 → API Tokens → Manage*: create a token with **Object Read & Write** permission, limited to those two buckets. The secret is shown only once.
5. Set the `Files__R2__*` variables in the hosting environment (see [Configuration per Environment](#configuration-per-environment)). `/health/ready` returns 503 if either bucket cannot be reached.

---

## Test

To run the full test suite (Architecture, Unit, and Integration tests):

```bash
dotnet test EventsWorld.slnx
```

If you have already built the solution:

```bash
dotnet test EventsWorld.slnx --no-build
```

### Test Suites
* **`EventsWorld.ArchitectureTests`**: Enforces module isolation, `Domain` purity, the layer dependency rule, `internal` type visibility, and module registration in `Program.cs` using `NetArchTest.Rules`.
* **`EventsWorld.UnitTests`**: Covers `Shared.Kernel` building blocks (`Result`, `Error`, `Money`, `Entity`, `AggregateRoot`), log masking and the error-to-status mapping.
* **`EventsWorld.IntegrationTests`**: Boots the full application host in memory (`ApiFactory`, which adds test-only endpoints under `/test` in each route group) and checks:
  * the request pipeline: ProblemDetails, validation, rate limiting, CORS, security headers, correlation IDs, OpenAPI and Scalar, and that the real Serilog output never contains emails, tokens or personal data;
  * authentication and authorization with a local signing key and a fake JWKS (no Supabase needed): 401 without a valid token, participant tokens limited to their registration, event roles, Super Admin, suspended accounts, and the list of anonymous endpoints;
  * the database setup against a real PostgreSQL 17 started with Testcontainers: schemas, history tables, extensions, the `anon`/`authenticated` lockout, `ew_app` without DDL, the pooler settings and `/health/ready`;
  * the ledger rules, written as plain SQL and with simultaneous requests, and the file storage against a local S3 server. **Docker must be running.**

---

## Continuous Integration

`.github/workflows/ci.yml` runs on every pull request to `main`, on every push to `main`, and on demand (*Actions → CI → Run workflow*). The job **Build, format and test** fails on:

* a build warning (`-warnaserror`);
* a formatting difference (`dotnet format --verify-no-changes`);
* a failing unit, architecture or integration test. Integration tests use a real PostgreSQL container on the runner's Docker engine.

Test results appear as annotations and in the job summary. On failure, the `test-results` artifact (TRX files and hang dumps) is kept for 7 days. The job is limited to 10 minutes.

Before pushing, run the same checks locally:

```bash
dotnet build EventsWorld.slnx -warnaserror
dotnet format EventsWorld.slnx --verify-no-changes
dotnet test EventsWorld.slnx        # Docker must be running
```

To fix formatting automatically, run `dotnet format EventsWorld.slnx`. Text files use LF line endings (`.gitattributes`); in a clone made before that, the same command also converts the old CRLF files, without changes for Git.

> **Required check:** a repository admin must mark **Build, format and test** as a required status check in the branch protection rule for `main` (*Settings → Branches*), so a pull request cannot be merged until it passes.
