# Deed Finance

Personal finance management web app: track money across multiple accounts ("capitals") and currencies, log expenses and incomes, plan budgets, set savings goals, track debts and recurring utility bills, and get e-mail reminders.

Built with Clean Architecture (ASP.NET Core 10 + CQRS/MediatR) and an Angular 20 SPA.

<hr />

## Features

| Area | What it does |
| --- | --- |
| **Capitals** | Accounts/wallets with a balance and currency (`UAH`, `USD`, `EUR`, `PLN`, `CZK`). Can be excluded from the total, flagged "only for savings", reordered, sorted and searched. A capital that still has expenses/incomes/transfers cannot be deleted. |
| **Expenses / Incomes** | Records tied to a category and a capital, with purpose, payment date and tags. Expenses are returned grouped by category; a category can have a monthly limit (`MonthlyLimit`, `0` = none) that the expense breakdown compares with spending. |
| **Categories & Tags** | 16 seeded categories (expense and income types). Categories can be created, edited, soft-deleted and restored. Tags are free-form labels shared by expenses and incomes. |
| **Transfers** | Move money between two capitals, including cross-currency transfers (`Amount` leaves the source, `DestinationAmount` arrives at the destination). |
| **Budget planner** (estimations) | Ordered list of planned purchases with a budget amount/currency that can be linked to a capital and marked completed. |
| **Goals** | Savings goals with target/current amount, optional deadline and completion state; "Add funds" moves money from a capital into a goal (converted when currencies differ). |
| **Debts** | Money you borrowed or lent, with source, recipient, deadline, optional capital and paid flag. A lent debt takes money out of its capital and paying it back adds it again. A bank transaction can be recorded as a debt from the bank page. |
| **Utility bills** | Recurring monthly bills (due day of month, estimated amount). "Pay" creates an expense linked to the bill and decreases the capital balance. Metered bills (electricity, water, gas) take a price per unit; when paying you enter the current meter reading and the amount is the difference from last month's reading times the price. When there is no reading from last month you also enter the previous reading, so both readings are saved and the consumption is calculated from the two (readings must be greater than zero). |
| **Exchange rates** | Daily rates (USD, EUR, PLN, CZK vs. UAH) fetched from the PrivatBank public API, stored in the DB and cached in Redis. A currency-conversion dialog is available in the header. |
| **Bank details** | Reads client info (accounts, jars) from the Monobank personal API using a token from configuration. |
| **Bank connections** | Signed-in users connect Privat24 Business (Autoclient token) and Monobank (personal token). Every account becomes its own connection that can be linked to a capital, counted or hidden, and disconnected per bank. New accounts of a connected Privat24 token are listed as available and refreshed daily. |
| **Bank transactions** | The bank page has one tab per bank, account and currency filters, a summary (in, out, net, by day/month/year, where money came from and went, exchanges shown separately) and a paged list. History is imported in the background, up to 10 years, and can be cancelled. |
| **User settings & reminders** | Main currency plus optional e-mail reminders (balance summary, expense logging, unpaid debts) on user-defined cron schedules, plus a separate utility-bill report (overdue and due within 5 days) on its own preset or custom cron schedule. Schedules run in a time zone you choose in the profile (UTC when none is set). |
| **Bank capitals & imports** | A bank account can get a managed capital that follows the bank balance and cannot be edited by hand; categories are suggested from the Monobank MCC and keywords, each transaction shows the balance left, and history imports show progress with Cancel in the notification bell. |
| **AI category suggestions** | Optional and off by default (`AnthropicSettings` in `appsettings.json` plus a profile opt-in): for pending bank transactions that no rule or keyword recognises, the merchant name, bank category code and direction are sent to Claude to suggest a category. The suggestion is only shown (marked "AI suggestion"), never applied automatically. |
| **Statement import (XLSX)** | One import button in the capitals panel reads a bank statement spreadsheet (date, category, card, description, amount in card currency, card currency, amount in transaction currency, transaction currency, rest at the end of the period, rest currency). For every card in the file you choose to update one of your capitals or create a new one, pick what happens to the balance (leave it, add the rows, or set it to the statement's rest) and tick the rows. Rows that were already imported, or look like entries you added, are flagged, and the bank's category is used when you have a category with the same name. The file is read in memory and never stored. |
| **Anonymous demo mode** | Most endpoints work without signing in. Anonymous visitors share the `System` user and are limited to **3 created items per entity**; signing in removes the limit. |
| **Recently deleted** | Capitals, expenses, incomes, transfers, goals, debts, budget items and utility bills you delete are kept for 6 months. The "Recently deleted" page (`/deleted`, also linked from the profile) lists them with the time left and a Restore button. Restoring puts the balance change back; an item whose capital or category is deleted explains what to restore first, and restoring a capital also brings back the records deleted with it. |
| **Theme** | Dark/light theme, remembered in `localStorage` (`deed-theme`) and defaulting to the OS preference. |

## Tech stack

- **Backend:** ASP.NET Core 10 (Minimal APIs), EF Core 10 (SQL Server), MediatR (CQRS), FluentValidation, Quartz.NET (background jobs), Serilog, Polly/`Microsoft.Extensions.Http.Resilience`, Swashbuckle (Swagger), health checks.
- **Infrastructure:** SQL Server 2022, Redis 7 (distributed cache), SMTP (e-mail), Auth0 (OpenID Connect).
- **Frontend:** Angular 20 (NgModules + standalone components), SCSS with CSS custom properties, Font Awesome 7, Inter font, RxJS.
- **Tests:** xUnit, NSubstitute, FluentAssertions, `Microsoft.AspNetCore.Mvc.Testing`.
- **Delivery:** Docker / Docker Compose, GitHub Actions, Fly.io (API), Netlify (UI).

## Repository layout

```
.
├── src
│   ├── Deed                       # Backend solution (Deed.slnx)
│   │   ├── Deed.Domain            # Entities, enums, repository interfaces, Result/Error types
│   │   ├── Deed.Application       # CQRS commands/queries/handlers, validators, specifications, auth, settings
│   │   ├── Deed.Infrastructure    # EF Core (DbContext, configurations, repositories), Redis, SMTP, Quartz jobs
│   │   └── Deed.Api               # Minimal API endpoints, middleware, DI, Program.cs, Dockerfile
│   └── WebUI                      # Angular SPA (+ nginx.conf, Dockerfile, Netlify proxy function)
├── tests
│   ├── Deed.Tests.Unit            # Handler/validator/job unit tests (CI runs these)
│   ├── Deed.Tests.Integration     # Endpoint tests against a real SQL Server (WebApplicationFactory)
│   └── Deed.Tests.Common          # Shared test helpers (MockHttpMessageHandler)
├── .github/workflows              # backend-deploy, frontend-deploy, claude
├── docker-compose.yml             # one stack: API + PostgreSQL + Redis (+ UI, backup, tunnel, SQL Server via profiles)
├── fly.toml                       # Fly.io app config for the API
├── Directory.Build.props          # net10.0, nullable, warnings-as-errors, SonarAnalyzer
└── CLAUDE.md                      # Conventions for AI coding assistants
```

### Backend architecture

Dependencies point inwards: `Api -> Infrastructure -> Application -> Domain`.

```
HTTP request
  -> Endpoint (IEndpoint.MapEndpoint, auto-registered by reflection)
  -> MediatR ISender
  -> ValidationPipelineBehavior (FluentValidation) -> RequestLoggingPipelineBehavior
  -> Command/Query handler (repositories + IUnitOfWork + IUser)
  -> Result<T>  ->  ResultExtensions.Process()  ->  200 / 204 / ProblemDetails
```

- Every feature lives in `Deed.Application/<Feature>/` with `Commands/{Create,Update,Delete}`, `Queries/GetAll`, `Requests`, `Responses`, `Specifications` and a `<Feature>Extensions.cs` (`ToEntity`, `ToResponse(s)`, `ApplyUpdate`).
- Queries are expressed as specifications (`BaseSpecification<T>`: criteria, includes, ordering, paging) and evaluated in `Deed.Infrastructure`.
- Handlers never throw for business errors; they return `Result`/`Result<T>` with an `Error` whose `ErrorType` (`Failure`, `Validation`, `BadRequest`, `NotFound`, `Conflict`) maps to an HTTP status (500/400/400/404/409). Unhandled exceptions go through `GlobalExceptionHandler` (RFC 7807 problem details).
- **Soft delete:** entities implement `ISoftDeletableEntity`; a global query filter hides `IsDeleted` rows and `UpdateAuditableEntitiesInterceptor` turns `Delete` into `IsDeleted = true` and stamps `DeletedAt`. Deleted records stay recoverable for 6 months (`SoftDeleteSettings:RetentionMonths`), then the daily `DailyMaintenanceJob` removes them for good.
- **Audit:** `IAuditableEntity` (`CreatedAt/By`, `UpdatedAt/By`) is filled by the same interceptor. `CreatedBy` is the OIDC `name` claim (or `System` when anonymous) and is also what scopes each user's data.

### Frontend architecture

- `src/WebUI/src/app/core` - layout (header/footer/error page), HTTP interceptors, shared models/types, theme service.
- `src/WebUI/src/app/modules` - feature modules: `home` (dashboard: budget planner, goals, debts, quick transaction/transfer/salary dialogs), `capital`, `expense` (including utility bills and tag service), `incomes`, `category`, `auth`.
- `src/WebUI/src/app/shared` - reusable components (dialogs, form builder, inputs, icons, currency), pipes and services (notifications, overlays, exchange rates, section loading).
- Routes (lazy-loaded): `/` (home), `/capitals`, `/expenses`, `/incomes`, `/error` (everything else redirects to `/error`).
- HTTP interceptor chain (in order): `credentials` (adds `withCredentials`) -> `error` (401 resets the session, other errors become toast messages; outside `retry` so it toasts once) -> `retry` (GET only, 2 retries with back-off on network/5xx errors) -> `sectionLoading` (per-section loading flags derived from the URL).
- `AuthService.me()` calls `/api/users/me`; `login()`/`logout()` navigate to `/api/auth/login` and `/api/auth/logout`.

## Getting started

### Prerequisites

- .NET SDK 10.0 (`src/Deed/global.json`)
- Node.js 20+ and npm
- Docker (for SQL Server and Redis)
- `dotnet-ef` CLI: `dotnet tool install --global dotnet-ef`
- An Auth0 application (domain, client id/secret, API audience) if you want to sign in

### 1. Start dependencies / full backend with Docker

There is one compose file and one `deed.api` service for every environment. Everything that differs comes from a git-ignored `.env` file (copy `.env.example`, at least `POSTGRES_PASSWORD` is required); no password lives in the repository.

```bash
cp .env.example .env            # then set POSTGRES_PASSWORD (and the Auth0 values to sign in)

# API (http://localhost:8000) + PostgreSQL (127.0.0.1:8003) + Redis; the schema is created on start
docker compose up -d --build

# plus the nginx-served UI on http://localhost:4200
docker compose --profile ui up -d --build

# plus the SQL Server container (only needed as the source of a data copy, set MSSQL_SA_PASSWORD)
docker compose --profile mssql up -d deed.db
```

The API container listens on 8080 and is published on `API_PORT` (default 8000), which is also where `ng serve` proxies `/api` (`src/WebUI/proxy.conf.json`). `ASPNETCORE_ENVIRONMENT` defaults to `Development` (no HTTPS redirect, Swagger); set it to `Production` behind a TLS proxy or tunnel. If `ng serve` answers 500 and the API log stays empty, nothing is listening on `localhost:8000`: run `docker compose ps` and check that the API is healthy.

### 2. Run the API without Docker

Start only the infrastructure (`docker compose up -d deed.postgres deed.redis`) and give the API the connection string through user secrets or the environment, never through a committed file:

```bash
cd src/Deed/Deed.Api
dotnet user-secrets set DatabaseProvider PostgreSql
dotnet user-secrets set DatabaseConnection "Host=localhost;Port=8003;Database=DeedDB;Username=<POSTGRES_USER>;Password=<POSTGRES_PASSWORD>"
dotnet run --launch-profile http
```

- API: `http://localhost:8000`, Swagger UI: `http://localhost:8000/swagger` (Development only).
- Migrations are applied automatically on startup **in Development only**.
- Put Auth0 values in user secrets (`dotnet user-secrets set "AuthSettings:ClientId" "..." --project src/Deed/Deed.Api`) or environment variables (`AuthSettings__ClientId`).

### 3. Run the UI

```bash
cd src/WebUI
npm install
npx ng serve --configuration=development   # http://localhost:4200
```

`proxy.conf.json` forwards `/api` to `http://localhost:8000`, so the SPA and API appear on one origin (needed for the auth cookie).

### Build and test

```bash
dotnet build src/Deed/Deed.Api
dotnet test tests/Deed.Tests.Unit
cd src/WebUI && npx ng build --configuration=production
cd src/WebUI && npx ng lint
```

## Configuration

Backend settings come from `appsettings*.json`, user secrets and environment variables (use `__` as the section separator, e.g. `WebUrlSettings__UIUrl`).

| Key | Purpose |
| --- | --- |
| `DatabaseProvider` | `SqlServer` (default in `appsettings.json`) or `PostgreSql`. |
| `DatabaseConnection` | Connection string of the selected provider (SQL Server or Npgsql format). |
| `ConnectionStrings:Redis` | Redis (`host:port` or `redis[s]://:password@host:port`). Default `localhost:6379`; Compose sets `deed.redis:6379`. |
| `AuthSettings:{Domain,ClientId,ClientSecret,Audience,RolesClaim}` | Auth0 OpenID Connect settings. `RolesClaim` (`https://deed-app/roles`) is the custom claim that carries the roles. |
| `WebUrlSettings:{UIUrl,AllowedHeaders,AllowedMethods}` | Frontend origin used for CORS (credentials allowed) and post-login/logout redirects. |
| `ProxySettings:Key` | Shared secret the Netlify proxy sends as `X-Internal-Proxy-Key` (same value as `PROXY_SECRET`). When set, every request except `/health/live` without the matching header gets 403, and the client IP is read from `X-Client-Ip`. When empty (local development, Compose) the check is off and a warning is logged in production. |
| `RateLimitSettings:{ApiPermitsPerMinute,BankPermitsPerMinute,AuthPermitsPerMinute}` | Fixed one-minute windows per user (or client IP when anonymous): all `/api` calls (default 300), bank connect/sync/history/refresh calls (10) and `api/auth/login` (10). Exceeding one returns 429 with `Retry-After`. |
| `BankSettings:ExchangeRates` | PrivatBank rates URL (`{0}` = `dd.MM.yyyy`). |
| `SmtpSettings:{Host,Port,Username,Password,FromAddress}` | SMTP server for reminders (SSL is always enabled). |
| `BackgroundJobsSettings:{CronExchangeSchedule,CronReminderCheckSchedule,CronBankSyncSchedule,CronMaintenanceSchedule}` | Quartz cron expressions for the rates job (default `0 0 9 * * ?`), the reminder checks (`0 0/15 * * * ?`), the bank sync (`0 0/5 * * * ?`), the daily maintenance (`0 30 3 * * ?`). The history backfill has no schedule. |
| `PrivatAutoclientSettings:{ChunksPerRun,ChunkDelayMs,SyncIntervalMinutes,MaxPages}` | How many 30-day history chunks Privat24 imports per run (default 6, 1s apart), the minimum minutes between automatic syncs of one Privat24 connection (default 30) and the page cap per statement request (default 50). |
| `DataProtectionSettings:{CertificateBase64,CertificatePassword,ReprotectExistingKeys}` | Optional. A PKCS#12 certificate (base64) that encrypts the data protection key ring stored in the database, so a copy of the database no longer exposes the bank tokens. Without it the keys stay in plain text and a warning is logged. Set `ReprotectExistingKeys` to `true` once, after taking a database backup, to create a new key, re-encrypt every bank token and delete the plain-text keys; signed-in users must then sign in again. |
| `MemoryCacheSettings:{ExchangesTimespanInHours,CategoriesTimespanInHours}` | Redis TTLs for exchange rates (12h) and categories (1h). |
| `Serilog` | Logging. Development also writes JSON logs to `logs/log-.txt`. |

Never commit real secrets - the values in `appsettings.Development.json` are placeholders.

## Authentication

- Cookie authentication (HttpOnly, `SameSite=Lax`, secure, 8 hour sliding expiration) backed by an Auth0 OpenID Connect challenge (authorization-code flow, scopes `openid profile email offline_access`).
- `GET /api/auth/login?returnUrl=/path` starts the login, `GET /api/auth/logout` clears the cookie and redirects through Auth0's `/v2/logout`, `GET /api/users/me` returns the profile, roles and user settings.
- API calls from the SPA never get redirected to Auth0: a challenge on `/api/*` returns `401` unless it is the explicit login endpoint.
- Signed-in users are required for `/api/users/me`, `GET /api/user-settings`, `/api/bank-connections/*`, `/api/bank-notifications/*`, creating budget estimations, category writes (create, update, delete, restore) and `POST /api/tags`. `DELETE /api/tags/{id}` additionally requires the `admin` role. All other endpoints are anonymous-accessible and operate on the `System` user until the visitor signs in (see anonymous limits above).
- Data protection keys are persisted in the database (`DataProtectionKeys` table) so cookies survive restarts and multiple instances. Configure `DataProtectionSettings:CertificateBase64` to encrypt them at rest.

## API overview

All routes are prefixed with `/api`. Request/response bodies are JSON; errors are RFC 7807 problem details with an `errors` array.

| Resource | Routes |
| --- | --- |
| Capitals | `POST /capitals/all` (search/sort/filter), `GET /capitals/{id}`, `POST /capitals`, `PUT /capitals/{id}`, `DELETE /capitals/{id}`, `PUT /capitals/orders`, `PATCH /capitals/{id}/include-in-total`, `PATCH /capitals/{id}/savings-only` |
| Expenses | `GET /expenses?capitalId=&periodStart=&periodEnd=` (grouped by category, period filters on `PaymentDate`, end exclusive), `GET /expenses/{id}`, `POST /expenses`, `PUT /expenses`, `DELETE /expenses/{id}` |
| Incomes | `GET /incomes?periodStart=&periodEnd=`, `GET /incomes/{id}`, `POST /incomes`, `PUT /incomes`, `DELETE /incomes/{id}` |
| Categories | `GET /categories`, `POST /categories`, `PUT /categories/updateRange`, `DELETE /categories/{id}`, `POST /categories/{id}/restore` |
| Tags | `GET /tags`, `POST /tags`, `DELETE /tags/{id}` |
| Transfers | `GET /transfers`, `POST /transfers`, `DELETE /transfers/{id}` |
| Budget estimations | `POST /budget-estimations/all`, `POST /budget-estimations`, `PUT /budget-estimations/{id}`, `PUT /budget-estimations/orders`, `DELETE /budget-estimations/{id}` |
| Goals | `GET /goals`, `POST /goals`, `PUT /goals/{id}`, `POST /goals/{id}/funds`, `PUT /goals/orders`, `DELETE /goals/{id}` |
| Debts | `GET /debts` (each item has `direction` `Borrowed`/`Lent` and `isBankLinked`), `POST /debts` (optional `direction`), `PUT /debts/{id}`, `PUT /debts/orders`, `DELETE /debts/{id}` |
| Utility bills | `GET /utility-bills`, `POST /utility-bills`, `PUT /utility-bills/{id}`, `POST /utility-bills/{id}/pay`, `DELETE /utility-bills/{id}` |
| Exchanges | `GET /exchanges` |
| Bank connections (signed-in) | `GET /bank-connections`, `POST /bank-connections/privat` (`{ token, iban, label }`, validated against the bank, token stored encrypted), `POST /bank-connections/privat/accounts` (`{ token }`, lists the token's accounts), `POST /bank-connections/monobank` (`{ token, accountId, iban, label }`), `POST /bank-connections/monobank/accounts`, `PUT /bank-connections/{id}` (label, capital, auto-add, categories), `PUT /bank-connections/{id}/excluded` (`{ excluded }`, hides an account from the bank page and stops syncing it), `DELETE /bank-connections/provider/{provider}` (removes a whole bank with its accounts and stored transactions), `POST /bank-connections/sync` |
| Bank history (signed-in) | `POST /bank-connections/history` (`{ from, to? }`, up to 10 years, runs in the background), `DELETE /bank-connections/history` (cancels the running import) |
| Bank accounts (signed-in) | `GET /bank-accounts` (accounts of the connected tokens, with the connection they belong to), `POST /bank-accounts/refresh`, `POST /bank-accounts/{id}/connect` (connects an available account with the stored token) |
| Bank transactions (signed-in) | `GET /bank-transactions?page=&pageSize=&type=&status=&connectionId=&provider=&currency=`, `GET /bank-transactions/summary?period=day\|month\|year&connectionId=&provider=&from=&to=` |
| Bank notifications (signed-in) | `GET /bank-notifications?unreadOnly=&limit=`, `POST /bank-notifications/read` (`{ ids }`, empty = all), `POST /bank-notifications/{id}/import` (`{ categoryId }`), `POST /bank-notifications/{id}/dismiss`, `POST /bank-notifications/{id}/as-transfer` (`{ capitalId, amount?, rememberRule, convertPast }`, records the transaction as a transfer from/to one of your own accounts), `POST /bank-notifications/{id}/as-category` (`{ categoryId, rememberRule, convertPast }`), `POST /bank-notifications/{id}/as-debt` (`{ rememberRule, convertPast }`, records it as a lent debt when money left the account or a borrowed one when it arrived) |
| Bank rules (signed-in) | `GET /bank-rules`, `DELETE /bank-rules/{id}` |
| Dashboard | `GET /dashboard/summary?currency=&capitalIds=&periodStart=&periodEnd=` (totals, category breakdowns and budget, converted server-side) |
| User | `GET /auth/login`, `GET /auth/logout`, `GET /users/me`, `GET /user-settings`, `PUT /user-settings` |
| Deleted items (signed-in) | `GET /deleted-items` (`retentionMonths`, `items[]` with `kind`, `id`, `title`, `details`, `amount`, `currency`, `direction`, `deletedAt`, `expiresAt`, `restoreBlockedReason`), `POST /deleted-items/{kind}/{id}/restore` (`kind`: `Capital`, `Expense`, `Income`, `Transfer`, `Goal`, `Debt`, `BudgetEstimation`, `UtilityBill`; returns `{restored}`) |

Operational endpoints (no `/api` prefix): `GET /health/live` (liveness, no dependency checks) and `GET /health` (SQL Server + Redis checks).

## Background jobs (Quartz.NET)

| Job | Schedule | What it does |
| --- | --- | --- |
| `UpsertLatestExchangeJob` | `CronExchangeSchedule` and once at startup | Fetches rates from PrivatBank, inserts/updates `Exchanges`, clears the Redis exchange cache. |
| `BalanceReminderJob` | every 15 min | For users whose own cron (`BalanceReminderCron`, in the user time zone) fired in the last 15 minutes, e-mails the total balance of "include in total" capitals converted to the user's main currency. |
| `ExpenseReminderJob` | every 15 min | E-mails a reminder to log expenses (`ExpenseReminderCron`). |
| `DebtReminderJob` | every 15 min | E-mails unpaid debts, flagging overdue and due-within-7-days items (`DebtReminderCron`). |
| `UtilityBillReminder` | every 15 min | E-mails a formatted table of active, unpaid utility bills that are overdue or due within 5 days (`UtilityBillReminderCron`, custom cron allowed, in the user time zone, at most hourly). It is a section of the summary e-mail (needs e-mail notifications on, shares the summary schedule and time zone); nothing is sent when no bill qualifies. |
| `BankTransactionSyncJob` | `CronBankSyncSchedule` (default every 5 min) | Polls the Privat24 Autoclient and Monobank statements for every active, counted bank connection and stores each new transaction as a `BankNotification` (in-app bell, optional e-mail when `BankAlertsEmailEnabled`). Privat24 connections are skipped when synced in the last 30 minutes because the bank only returns closed days. A rejected token marks the connection `TokenInvalid` and raises one reconnect notification. |
| `BankBackfillJob` | on demand: right after an import starts, then a minute after each run while history is left | Walks the history of connections with a running import backwards: one chunk per run for Monobank, several for Privat24. A failed chunk is retried; ten failures in a row stop the import. |
| `DailyMaintenanceJob` | `CronMaintenanceSchedule` (default daily 03:30 UTC) and once at startup | Three independent steps: hard-deletes soft-deleted rows older than the retention period (6 months, children before parents); reads the accounts and balances of every connected Privat24 token (accounts that are not connected yet appear as available in the profile); copies every `RepeatMonthly` estimation into the new month (user time zone, same day clamped to the month length, not completed) and moves the flag to the copy, so a second run never duplicates it. |

Reminders require `EmailNotificationsEnabled`, an e-mail address and a working `SmtpSettings` section. All jobs use `[DisallowConcurrentExecution]`.

## Testing

- **Unit tests** (`tests/Deed.Tests.Unit`): one test class per handler/validator/job, `Arrange / Act / Assert` comments, `NSubstitute` mocks for all dependencies, `FluentAssertions`. Run with `dotnet test tests/Deed.Tests.Unit`. This is what CI runs.
- **Integration tests** (`tests/Deed.Tests.Integration`): boot the real API through `WebApplicationFactory` with a fake auth handler (user `integration-test-user`), Quartz and health checks removed, and a throwaway `DeedDB_IntegrationTests` database that is dropped, migrated and dropped again by the fixture. They need SQL Server on `localhost,8002` (`docker compose up -d deed.db`) and EF migrations present locally. Not run in CI.
- **Frontend:** Karma/Jasmine is configured (`ng test`), but no spec files exist yet. `ng lint` runs ESLint with the Angular rules.

## CI/CD and hosting

| Part | Hosting | Pipeline |
| --- | --- | --- |
| Backend API | Google Cloud `e2-micro` VM (Always Free, Docker, Cloudflare Tunnel; see "Free hosting on a Google Cloud e2-micro") | `.github/workflows/backend-deploy.yml`: build + unit tests on PRs and `master`; on `master` builds the image, pushes it to `ghcr.io/<owner>/deed-api` and runs `docker compose pull` + `up -d` on the VM over SSH (secrets `DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_SSH_KEY`, `DEPLOY_PATH`, `API_URL`). |
| Frontend | [Netlify](https://www.netlify.com) | `.github/workflows/frontend-deploy.yml`: `ng build --configuration=production` on PRs and `master`; on `master` publishes `dist/deed/browser` (secrets `NETLIFY_AUTH_TOKEN`, `NETLIFY_SITE_ID`). |
| Database | Aiven free PostgreSQL (see the PostgreSQL section); SQL Server on FreeAspNetHosting is the migration source | Provider and connection string supplied through `DatabaseProvider` and `DatabaseConnection`. |
| AI assistant | GitHub Action `claude.yml` | Responds to `@claude` mentions in issues/PRs (secret `ANTHROPIC_API_KEY`). |

On Netlify the SPA talks to the API through the serverless function `src/WebUI/netlify/functions/api.mts`, which proxies `/api/*`, `/signin-oidc` and `/signout-callback-oidc` to `BACKEND_URL` and adds an `X-Internal-Proxy-Key` header (`PROXY_SECRET`). This keeps the auth cookie first-party to the Netlify domain. `src/WebUI/src/_redirects` provides the SPA fallback. In the nginx image, `/api/` is proxied to `deed.api:8000` instead.

# DB

<h2>Creating migrations</h2>

> **Note:** the `Persistence/Migrations` folder is git-ignored, so a fresh clone has **no migrations**. Generate the initial one locally before running the API (Development applies pending migrations on startup) or the integration tests.

1. To create a migration, open the repository root in a terminal.

1.1. Install EF Core tools for CLI:
'<code>
dotnet tool install --global dotnet-ef
</code>'

2. The next step is to delete the old migrations (if it has the same name of yours), if any, and that is the folder '<b>Migrations</b>' and enter:
'<code>
dotnet ef migrations add Template --startup-project src/Deed/Deed.Api --project src/Deed/Deed.Infrastructure --output-dir Persistence/Migrations
</code>', instead of '<b>Template</b>' specify the desired name. After that, a new folder '<b>Migrations</b>' will appear with the current date and a snapshot of the database.

<h2>DB update via migrations</h2>

'<code>
dotnet ef database update --project src\Deed\Deed.Infrastructure\Deed.Infrastructure.csproj --startup-project src\Deed\Deed.Api\Deed.Api.csproj --context DeedDbContext
</code>'

Seed data (15 categories from `categories.json`; no capitals are seeded) is declared with `HasData` in the entity configurations and is therefore part of the generated migration.

Production does **not** migrate on startup (only Development does, or any environment with `MigrateOnStartup=true`), so run `dotnet ef database update` against the production database as part of a release. For PostgreSQL use `--project src/Deed/Deed.Infrastructure.Postgres --startup-project src/Deed/Deed.Infrastructure.Postgres` with `DEED_DESIGN_CONNECTION` set. An error like `relation "__EFMigrationsHistory" does not exist` means the migrations were never applied to that database.

<h2>PostgreSQL (second database provider)</h2>

The app runs on SQL Server or PostgreSQL; the provider is chosen with `DatabaseProvider` (`SqlServer` | `PostgreSql`) next to `DatabaseConnection`. SQL Server migrations stay in `Deed.Infrastructure` (git-ignored, see above); PostgreSQL migrations live in the **tracked** project `src/Deed/Deed.Infrastructure.Postgres` (baseline `InitialPostgres` plus `AddPostgresDatabaseObjects`, which installs the database objects below from `Sql/*.sql`).

Differences handled for PostgreSQL (all in `Deed.Infrastructure/Persistence/Postgres`, applied only when the provider is Npgsql):

- Filtered indexes written as `[IsDeleted] = 0` are rewritten to `"IsDeleted" = false`.
- Columns that SQL Server compared case-insensitively (tag names, bank external ids, IBANs, rule counterparties, capital/category/bill names ...) are `citext` (see `CaseInsensitiveColumns`); free-text searches use `ToUpper().Contains(...)`, which works on both providers (the database locale must know the alphabet, e.g. `en_US.UTF-8`, to fold Cyrillic).
- Specifications always end their `ORDER BY` with the entity `Id`, because PostgreSQL does not return ties in primary-key order; the bank summary loads one slim point per transaction and buckets it by day, month or year in the user's time zone (`UserSettings.TimeZoneId`, UTC when empty) in the handler, so both providers give the same buckets (SQL date parts differ: stored offset on SQL Server, UTC on Npgsql).
- `RowVersion` (Capital, TransferRequest) is filled by the trigger `deed_set_row_version`, so optimistic concurrency behaves like SQL Server `rowversion`.
- Every `DateTimeOffset` is converted to UTC before it is written (Npgsql rejects other offsets). PostgreSQL keeps microseconds, SQL Server 100 ns, so the last digit of a timestamp is truncated when data is copied.
- The procedure `deed_reset_sequences()` moves every identity sequence to `MAX(id)` (called by the migration and by the data copy).

<h3>Local PostgreSQL</h3>

```bash
# Docker (matches docker-compose, host port POSTGRES_PORT=8003, user POSTGRES_USER=deed, password from .env)
docker compose up -d deed.postgres
# Connection string:
#   Host=localhost;Port=8003;Database=DeedDB;Username=deed;Password=<POSTGRES_PASSWORD>
```

Rider / DataGrip: add a PostgreSQL data source with host `localhost`, port `8003`, the user and password from `.env` and database `DeedDB`, and tick "Show all databases" if the list only shows `postgres`. If port 8003 is not open, the container is not running (`docker compose ps`). A PostgreSQL installed on the host listens on 5432 and does not contain `DeedDB` unless you create it. The Docker volume keeps the user and password of its first start: after changing them in `.env`, run `docker compose down -v` (this deletes the local data).

Without Docker on Windows: `winget install PostgreSQL.PostgreSQL.17` (installs the server, `psql` and pgAdmin; `citext` ships with it), create the database (`psql -U postgres -c "CREATE DATABASE \"DeedDB\";"`) and use `Host=localhost; Port=5432; Database=DeedDB; Username=postgres; Password=<yours>`.

Run the API on it (Development applies the migrations on startup):

```powershell
$env:DatabaseProvider = 'PostgreSql'
$env:DatabaseConnection = 'Host=localhost;Port=8003;Database=DeedDB;Username=<user>;Password=<password>'
dotnet run --project src/Deed/Deed.Api
```

Create or apply PostgreSQL migrations (the design-time factory requires `DEED_DESIGN_CONNECTION`, there is no default):

```bash
dotnet ef migrations add <Name> --project src/Deed/Deed.Infrastructure.Postgres --startup-project src/Deed/Deed.Infrastructure.Postgres --output-dir Migrations
dotnet ef database update --project src/Deed/Deed.Infrastructure.Postgres --startup-project src/Deed/Deed.Infrastructure.Postgres
```

<h3>Copying the data from SQL Server</h3>

`tools/Deed.DataMigrator` reads every table (soft-deleted rows, audit columns and the DataProtection key ring included) with the SQL Server context and writes it with the Npgsql context, keeping the ids. Stop the API first, then:

```powershell
./scripts/migrate-mssql-to-postgres.ps1 `
    -Source "Server=localhost,8002; Database=DeedDB; User Id=sa; Password=<sa password>; TrustServerCertificate=True" `
    -Target "Host=localhost;Port=8003;Database=DeedDB;Username=<user>;Password=<password>"
```

Exit codes: 0 ok, 1 verification mismatch, 2 target not empty, 3 error, 64 invalid arguments (unknown options are rejected), 130 cancelled. The script builds the tool, prints a dry run (source row counts, pending target migrations), asks for confirmation and copies. The tool applies the PostgreSQL migrations to the target first (`-SkipMigrate` to skip), refuses to write into a target that already has data (exit code 2; use `-TruncateTarget` to replace it), resets the identity sequences and verifies per table the row count and the highest id, plus the totals of balances and amounts (exit code 1 on any `MISMATCH`). Cut-over: copy, switch `DatabaseProvider` and `DatabaseConnection` (for Fly.io `fly secrets set`), start the API, smoke test; the SQL Server database is left untouched, so rolling back is flipping the two settings back.

<h3>Self-hosting on a Raspberry Pi 5</h3>

The whole backend (API, PostgreSQL, Redis, daily backups and a Cloudflare tunnel) runs from the same `docker-compose.yml` with the `backup` and `tunnel` profiles. The Dockerfile picks `linux-arm64` or `linux-x64` from the build platform (`TARGETARCH`), so the same file builds for Fly.io and for the Pi.

1. Install Raspberry Pi OS 64-bit and Docker (with the compose plugin) and mount an SSD for the data (`DATA_DIR`, `BACKUP_DIR`); PostgreSQL wears an SD card out.
2. In Cloudflare Zero Trust create a tunnel, add the public hostname (for example `api.example.com`) with the service `http://deed.api:8080` and copy its token.
3. Copy `.env.example` to `.env` and fill it in (database password, `PROXY_SECRET`, `ASPNETCORE_ENVIRONMENT=Production`, Auth0 values, UI address, tunnel token, `POSTGRES_DATA`/`BACKUP_DIR` on the SSD).
4. `docker compose --profile backup --profile tunnel up -d --build` builds the arm64 image on the Pi (a few minutes) and starts everything. `MIGRATE_ON_STARTUP=true` (the default) creates or updates the PostgreSQL schema when the API starts.
5. Netlify: set `BACKEND_URL` to the tunnel address and keep `PROXY_SECRET` equal to the API's `ProxySettings__Key`. Auth0: update the callback and logout URLs. Set `PUBLIC_API_URL` (becomes `MonobankWebhookSettings__PublicBaseUrl`) so the Monobank webhook keeps working.
6. To bring the old data along, open an SSH tunnel to the Pi (`ssh -L 8003:127.0.0.1:8003 pi@<host>`, PostgreSQL only listens on the Pi's loopback) and run `./scripts/migrate-mssql-to-postgres.ps1 -Source <mssql> -Target "Host=localhost; Port=8003; Database=DeedDB; Username=deed; Password=<POSTGRES_PASSWORD>"`.

Backups: `deed.backup` writes a `pg_dump` per day (7 daily, 4 weekly, 3 monthly) to `BACKUP_DIR`; copy that folder off the Pi. Updating: `git pull` and re-run the `up -d --build` command. Unlike Fly.io nothing restarts the machine for you, so add a UPS and an external uptime check. The compose file was written without access to a Raspberry Pi or Docker, so run the first start while watching `docker compose logs -f deed.api`.

<h3>Free hosting on a Google Cloud e2-micro</h3>

The Always Free `e2-micro` (1 GB RAM, 2 shared vCPUs, 30 GB standard disk, regions `us-west1`, `us-central1`, `us-east1`; a card is required, re-check the limits on the Google Cloud free tier page) never sleeps, which the Quartz jobs and the Monobank webhook need. It only fits the light pieces, so the layout is: API + Redis + Cloudflare tunnel on the VM, PostgreSQL on Aiven (next section), UI on Netlify.

1. Create the VM (Debian/Ubuntu, standard persistent disk), a $1 budget alert, a 2 GB swapfile, and install Docker with the compose plugin. Clone the repository and copy `.env.example` to `.env`.
2. In `.env` set `DATABASE_PROVIDER=PostgreSql`, `DATABASE_CONNECTION` (Aiven, `SSL Mode=Require`), `API_IMAGE=ghcr.io/<owner>/deed-api:latest`, `ASPNETCORE_ENVIRONMENT=Production`, `CLOUDFLARE_TUNNEL_TOKEN`, `PROXY_SECRET`, `PUBLIC_API_URL`, the Auth0 and SMTP values. `POSTGRES_PASSWORD` is still required by the compose file; any value works because the PostgreSQL container is not started.
3. Redis is capped at 64 MB with LRU eviction. `ConnectionStrings:Redis` must exist (the API refuses to start without it) but a Redis outage only costs cache hits.
4. Start once by hand: `docker login ghcr.io`, then `docker compose --profile tunnel up -d --no-deps deed.api deed.redis deed.tunnel` (`--no-deps` keeps the local `deed.postgres` container down). After that every push to `master` deploys through the workflow.
5. Copy the data with `./scripts/migrate-mssql-to-postgres.ps1` from your PC straight to Aiven (stop the API first), then point Netlify `BACKEND_URL` and the Auth0 callback and logout URLs at the tunnel hostname.
6. Add an external uptime check on `/health/live`. The free outbound traffic is small (about 1 GB per month from North America), so never serve the UI from the VM.

<h3>Free hosting for the PostgreSQL database</h3>

Checked against the providers' pricing pages in December 2026, re-check before signing up. The API runs scheduled jobs every 5 and 15 minutes, so the database never idles.

| Provider | Free plan | Fit |
| --- | --- | --- |
| Aiven for PostgreSQL | 1 CPU, 1 GB RAM, 1 GB storage, no credit card, daily backups, single node, powers off when idle | Recommended: plain PostgreSQL, stays active because of the jobs |
| Supabase | 500 MB, 2 active projects, paused after 1 week of inactivity | Fallback; use the session pooler (IPv4) from the VM |
| Neon | 1 GB per project, 100 compute-hours per month, auto-suspend after 5 min | Not recommended: the 5-minute bank sync keeps the compute awake and uses the monthly quota up |

Use `SSL Mode=Require` in the hosted connection string and create the database in the region closest to the API VM.

Integration tests run on either provider: `DEED_TEST_PROVIDER=PostgreSql dotnet test tests/Deed.Tests.Integration` (`PostgresTestConnection` in `appsettings.Testing.json`, or `DEED_TEST_CONNECTION` to override the server for any provider). `DataMigratorEndToEndTests` also needs `DEED_MIGRATOR_TARGET_CONNECTION` (a PostgreSQL server) with the SQL Server provider, otherwise it is skipped; it deletes its target database afterwards. The CI job `postgres-tests` runs `DatabaseProviderBehaviourTests` and `ProviderParityEndpointTests` on a PostgreSQL 17 service. The default `docker compose up -d --build` already runs the API on PostgreSQL (port 8000). The PostgreSQL image must be Debian-based with a UTF-8 locale (`postgres:17`), because `citext` and `ToUpper()` need Unicode case mapping for Cyrillic names.

<h2>Project overview</h2>

- Backend > Google Cloud e2-micro (Docker, Cloudflare Tunnel)
- Frontend > netlify
- Database > Aiven PostgreSQL

# Tests

- Unit tests (xUnit, NSubstitute, FluentAssertions) - `dotnet test tests/Deed.Tests.Unit`
- Integration tests (real SQL Server) - `dotnet test tests/Deed.Tests.Integration`

# API

- CQRS + Mediatr
- Swagger UI in Development: `http://localhost:8000/swagger`

# Web UI

- For local development use <code>ng serve --configuration=development</code>
- Production budgets (`angular.json`): initial bundle warns at 600 kB / fails at 1.5 MB; any component style warns at 16 kB / fails at 24 kB.

## Known limitations

- There is a single compose setup at the repo root (`docker-compose.yml`, `docker-compose.dcproj`, `.env.example`); Visual Studio uses the same files through `Deed.slnx`. Secrets live only in the git-ignored `.env`, user secrets or the environment.
- The test projects still read their connection strings from `tests/Deed.Tests.Integration/appsettings.Testing.json`; override them with `DEED_TEST_CONNECTION`.
- `SECURITY.md` describes how to report vulnerabilities.
