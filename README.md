# Personal Finance Tracker API

A REST API for tracking personal finances: accounts, income and expense categories,
transactions, monthly budgets and reports. Built with ASP.NET Core (.NET 10), EF Core and PostgreSQL 16.

Every user has their own isolated data. Account balances are kept in sync automatically: creating, editing
or deleting a transaction updates the balance in the same database transaction.

## Features

- **Authentication**: registration and login with JWT access tokens, BCrypt password hashing,
  rate-limited auth endpoints.
- **Accounts**: Cash, BankCard and Savings accounts with a currency and an opening balance.
- **Categories**: income and expense categories with a colour. Names are unique per type.
- **Transactions**: full CRUD.
  - Filtering by date range, category, account and type.
  - Sorting by date or amount, and pagination.
  - The account balance is updated atomically.
- **Budgets**: a monthly limit per expense category, and a status view with spent vs. limit,
  remaining amount, percentage used and an over-budget flag.
- **Reports**: monthly summary, totals by category, and a 12-month income vs. expenses trend.
- **Validation**: FluentValidation on every input. All errors are returned as
  [ProblemDetails](https://www.rfc-editor.org/rfc/rfc9457) (400, 401, 404, 409, 500) with a `traceId`.
- **Swagger UI** with JWT support, plus a `/health` endpoint that also checks the database.
- **Demo data** in Development: one user, 3 accounts, 9 categories, about 6 months of transactions, and budgets.

## Tech stack

| Area | Technology |
| --- | --- |
| Runtime | .NET 10, ASP.NET Core Web API (controllers) |
| Database | PostgreSQL 16, Entity Framework Core 10 + Npgsql, snake_case naming |
| Security | JWT bearer authentication, BCrypt.Net-Next |
| Validation | FluentValidation 12 |
| API docs | Swashbuckle (Swagger / OpenAPI) |
| Tests | xUnit, Moq, Microsoft.AspNetCore.Mvc.Testing, Testcontainers (PostgreSQL) |
| Delivery | Docker (multi-stage), docker compose, GitHub Actions CI |

## Architecture

```
src/
  FinanceTracker.Domain          entities and enums (no dependencies)
  FinanceTracker.Application     services, DTOs, validators, repository/unit-of-work interfaces
  FinanceTracker.Infrastructure  EF Core DbContext, configurations, migrations, repositories,
                                 JWT + BCrypt, demo data seeder
  FinanceTracker.Api             controllers, authentication, exception handling, Swagger
tests/
  FinanceTracker.UnitTests         services and validators with mocked repositories
  FinanceTracker.IntegrationTests  real API + PostgreSQL 16 (Testcontainers)
```

Dependencies point inwards: Api → Infrastructure → Application → Domain. The services depend only on
abstractions, so they are unit-tested with Moq.

## Data model

```mermaid
erDiagram
    USERS ||--o{ ACCOUNTS : owns
    USERS ||--o{ CATEGORIES : owns
    USERS ||--o{ TRANSACTIONS : owns
    USERS ||--o{ BUDGETS : owns
    ACCOUNTS ||--o{ TRANSACTIONS : "booked on"
    CATEGORIES ||--o{ TRANSACTIONS : classifies
    CATEGORIES ||--o{ BUDGETS : limits

    USERS {
        uuid id PK
        varchar email UK "normalized, unique"
        varchar password_hash "BCrypt"
        varchar full_name
        timestamptz created_at
    }
    ACCOUNTS {
        uuid id PK
        uuid user_id FK
        varchar name
        varchar type "Cash | BankCard | Savings"
        char currency "ISO 4217"
        numeric balance "decimal(18,2)"
    }
    CATEGORIES {
        uuid id PK
        uuid user_id FK
        varchar name "unique per user and type"
        varchar type "Income | Expense"
        varchar color "#RRGGBB"
    }
    TRANSACTIONS {
        uuid id PK
        uuid user_id FK
        uuid account_id FK
        uuid category_id FK
        numeric amount "decimal(18,2), > 0"
        varchar type "Income | Expense"
        date date
        varchar note
    }
    BUDGETS {
        uuid id PK
        uuid user_id FK
        uuid category_id FK "expense category"
        int month "1-12"
        int year
        numeric limit_amount "decimal(18,2), > 0"
    }
```

The schema has these indexes and constraints:
- An index on `transactions (user_id, date)`.
- Indexes on every foreign key.
- A unique index on `users.email`.
- A unique index on `categories (user_id, type, name)`.
- A unique index on `budgets (user_id, category_id, year, month)`.
- Check constraints for positive amounts and valid months.

Accounts and categories that are still in use cannot be deleted; the API returns 409.

## Running with Docker

You need Docker with the compose plugin.

```bash
cp .env.example .env           # optional: change the passwords and the JWT key
docker compose up --build
```

- Swagger UI: <http://localhost:8080/swagger>
- Health: <http://localhost:8080/health>
- Demo user: `demo@financetracker.local` / `Demo1234!`

The API waits for PostgreSQL, applies the EF Core migrations, and seeds the demo data. Seeding happens only
when `ASPNETCORE_ENVIRONMENT=Development`, which is the compose default. For a real deployment, set
`ASPNETCORE_ENVIRONMENT=Production`, use a strong `JWT_SIGNING_KEY` and a strong database password, and
set `SEED_DEMO_DATA=false`.

## Running locally

Requirements: the .NET 10 SDK and PostgreSQL 16. The project's `global.json` pins the SDK. For example,
you can start just the database with `docker compose up db`.

```bash
dotnet tool restore                                   # dotnet-ef
dotnet run --project src/FinanceTracker.Api           # http://localhost:5080/swagger
```

`appsettings.Development.json` points to `localhost:5432` (user and password `postgres`), applies
migrations on startup and seeds the demo data. Change the connection string there, or set the
`ConnectionStrings__Default` environment variable.

Migrations:

```bash
dotnet ef migrations add <Name> -p src/FinanceTracker.Infrastructure -s src/FinanceTracker.Infrastructure -o Persistence/Migrations
dotnet ef database update -p src/FinanceTracker.Infrastructure -s src/FinanceTracker.Infrastructure
# database update uses FINANCE_TRACKER_DESIGN_CONNECTION if set
```

## Configuration

| Key (environment variable) | Description |
| --- | --- |
| `ConnectionStrings:Default` (`ConnectionStrings__Default`) | PostgreSQL connection string. Required. |
| `Jwt:SigningKey` (`Jwt__SigningKey`) | HMAC key, at least 32 characters. Required, checked at startup. |
| `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpiryMinutes` | Token settings. Defaults: `FinanceTracker`, `FinanceTracker.Clients`, `60`. |
| `Database:MigrateOnStartup` | Apply pending migrations when the app starts. |
| `Database:SeedDemoData` | Seed the demo user. Takes effect in Development only. |
| `Swagger:Enabled` | Enable Swagger outside Development. |
| `RateLimiting:AuthPermitLimit`, `RateLimiting:AuthWindowSeconds` | Login/register attempts per IP per window. Defaults: 10 per 60 s. |

`appsettings.json` contains no secrets. `appsettings.Example.json` and `.env.example` show every setting
with placeholders.

## API endpoints

All endpoints except `/api/auth/*` and `/health` require `Authorization: Bearer <token>`.
Enums are sent and returned as strings (`"Expense"`), dates as `yyyy-MM-dd`, and amounts with at most
2 decimal places.

### Auth

| Method | Route | Description |
| --- | --- | --- |
| POST | `/api/auth/register` | `{ email, password, fullName }` → 201 `{ accessToken, expiresAt, user }`. 409 if the e-mail is taken. |
| POST | `/api/auth/login` | `{ email, password }` → 200 `{ accessToken, expiresAt, user }`. 401 on wrong credentials. |

### Accounts

| Method | Route | Description |
| --- | --- | --- |
| GET | `/api/accounts` | List the user's accounts. |
| GET | `/api/accounts/{id}` | Get one account. |
| POST | `/api/accounts` | `{ name, type, currency, initialBalance }`. |
| PUT | `/api/accounts/{id}` | `{ name, type, currency }`. The balance is changed only by transactions. |
| DELETE | `/api/accounts/{id}` | 409 if the account has transactions. |

### Categories

| Method | Route | Description |
| --- | --- | --- |
| GET | `/api/categories?type=` | List categories, optionally only `Income` or `Expense`. |
| GET | `/api/categories/{id}` | Get one category. |
| POST | `/api/categories` | `{ name, type, color }`. |
| PUT | `/api/categories/{id}` | Update. The type cannot change while the category is in use. |
| DELETE | `/api/categories/{id}` | 409 if transactions or budgets use the category. |

### Transactions

| Method | Route | Description |
| --- | --- | --- |
| GET | `/api/transactions` | Filtered, sorted, paginated list (parameters below). |
| GET | `/api/transactions/{id}` | Get one transaction. |
| POST | `/api/transactions` | `{ accountId, categoryId, amount, type, date, note }`. The type must match the category. |
| PUT | `/api/transactions/{id}` | Update. The old effect on the balance is reverted and the new one applied, also when the account changes. |
| DELETE | `/api/transactions/{id}` | Delete and revert the balance. |

Query parameters for the list:
- `from`, `to`: an inclusive date range.
- `categoryId`, `accountId`, `type` (`Income` or `Expense`): filters.
- `sortBy`: `Date` (default) or `Amount`.
- `sortDirection`: `Desc` (default) or `Asc`.
- `page`: from 1.
- `pageSize`: 1–100, default 20.

The response is `{ items, page, pageSize, totalCount, totalPages, hasNextPage, hasPreviousPage }`.

### Budgets

| Method | Route | Description |
| --- | --- | --- |
| GET | `/api/budgets?year=&month=` | List budgets, optionally of one year or month. |
| GET | `/api/budgets/{id}` | Get one budget. |
| POST | `/api/budgets` | `{ categoryId, month, year, limitAmount }`. Expense categories only, one per category and month. |
| PUT | `/api/budgets/{id}` | Update. |
| DELETE | `/api/budgets/{id}` | Delete. |
| GET | `/api/budgets/status?year=&month=` | Per budget: `limitAmount`, `spent`, `remaining`, `percentUsed`, `isOverBudget`; plus totals. |

### Reports

| Method | Route | Description |
| --- | --- | --- |
| GET | `/api/reports/monthly-summary?year=&month=` | `{ income, expenses, balance, transactionCount }`, where balance = income − expenses. |
| GET | `/api/reports/by-category?from=&to=` | Total, count and share of each category within its type. Defaults to the current month. |
| GET | `/api/reports/yearly-trend` | Income, expenses and net for each of the last 12 months, current month included. |

### Other

| Method | Route | Description |
| --- | --- | --- |
| GET | `/health` | `Healthy` when the API can reach the database. |
| GET | `/swagger` | Swagger UI (Development, or when `Swagger:Enabled` is set). |

### Example

```bash
TOKEN=$(curl -s -X POST http://localhost:8080/api/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"demo@financetracker.local","password":"Demo1234!"}' | jq -r .accessToken)

curl -s "http://localhost:8080/api/transactions?type=Expense&sortBy=Amount&pageSize=5" \
  -H "Authorization: Bearer $TOKEN"
```

Example validation error (400):

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "instance": "POST /api/accounts",
  "errors": { "currency": ["Currency must be a 3-letter ISO 4217 code, e.g. EUR."] },
  "traceId": "00-…"
}
```

## Tests

```bash
dotnet test tests/FinanceTracker.UnitTests          # no external dependencies
dotnet test tests/FinanceTracker.IntegrationTests   # needs Docker (Testcontainers starts postgres:16-alpine)
```

Without Docker, the integration tests can use an existing PostgreSQL server. They create a temporary
database on it and drop it afterwards:

```bash
FINANCE_TRACKER_TEST_DB="Host=localhost;Port=5432;Username=postgres;Password=postgres;Database=postgres" \
  dotnet test tests/FinanceTracker.IntegrationTests
```

- **Unit tests** cover the service rules: balance changes, ownership, validation, conflicts, budget status
  and the report calculations.
- **Integration tests** run the real API against PostgreSQL: authentication, user isolation,
  balance consistency (including concurrent requests), filtering and pagination, reports, and budgets.
- **CI**: GitHub Actions runs both suites, builds the Docker image and smoke-tests `docker compose`.

## Notes

- Report totals add up amounts as recorded, regardless of account currency. Use accounts in one currency
  for meaningful totals.
- Balances are updated with `UPDATE ... SET balance = balance + @delta` inside the same database
  transaction as the transaction row, so concurrent requests cannot lose updates.
