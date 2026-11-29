# Technical notes

<!-- Skeleton: structure, diagram and bullet points only. TODO(owner): rewrite every section in your own words. -->

## Architecture

```
Vue 3 SPA (Frontend/)  --HTTPS/JSON-->  ASP.NET Core Web API (Backend/Atm.Api)  --EF Core-->  SQLite file (atm.db)

                                         Controllers   HTTP only: request shape, status codes
                                              |
                                         BankingService  business rules + one transaction per operation
                                              |
                                         AppDbContext  persistence (EF Core), schema, CHECK, seed
```

Controllers (`Controllers/`)
- TODO(owner): one paragraph.
- `[ApiController]` rejects badly shaped requests with 400 before the action runs; actions are one line and contain no try/catch.

Service (`Services/BankingService.cs`)
- TODO(owner): one paragraph.
- All money rules and all transactions live here; returns DTOs.

Persistence (`Data/AppDbContext.cs`, `Domain/`)
- TODO(owner): one paragraph.
- Entities `Account` and `LedgerEntry`; migrations applied on startup.

Errors (`Errors/BankingExceptionHandler.cs`)
- TODO(owner): one paragraph.
- Business-rule exceptions -> RFC 9457 ProblemDetails: invalid amount / same-account transfer 400, unknown account 404, insufficient funds 422, anything else a generic 500.

## Key decisions

| Decision | Alternative | Why | Trade-off |
|---|---|---|---|
| Controller -> Service -> DbContext | Repository + Unit of Work classes | TODO(owner): DbContext already is both | TODO(owner) |
| Controllers | Minimal APIs / vertical slices / CQRS-lite | TODO(owner): layers visible for review | TODO(owner) |
| One `BankingService` | `AccountService` + `TransferService` | TODO(owner) | TODO(owner) |
| SQLite file | MySQL / Postgres | TODO(owner): runs with `dotnet run` only | TODO(owner): one writer at a time |
| Integer cents (`long`) | `decimal` column | TODO(owner): SQLite stores decimal as text (no safe SUM/ORDER BY/CHECK) | TODO(owner) |
| IMMEDIATE transaction | Optimistic concurrency (`Version` column + retry/409) | TODO(owner) | TODO(owner) |
| Rules in the service | Stored procedures | TODO(owner) | TODO(owner) |
| Exceptions + one handler | Result pattern | TODO(owner) | TODO(owner) |
| 422 for insufficient funds | 400 / 409 | TODO(owner) | TODO(owner) |
| History ordered by `Id` | Ordered by `CreatedAt` | TODO(owner): strictly increasing even when timestamps tie | TODO(owner) |
| Direct API calls with CORS | Vite dev proxy | TODO(owner): keeps the CORS restriction real | TODO(owner) |

## Money integrity

Flow (deposit, withdraw and transfer):

```
validate amount -> BEGIN IMMEDIATE -> read account(s) -> check rules -> update balance(s)
                -> append ledger row(s) -> SaveChanges -> COMMIT
                   (any exception: transaction disposed = ROLLBACK)
```

- SQLite write lock: TODO(owner). Microsoft.Data.Sqlite starts transactions as `BEGIN IMMEDIATE`, so the lock is taken before the balance is read. Proven by `SqliteLockingTests` (also holds in WAL mode, which EF Core enables).
- Without the transaction (checked once, then reverted): 30 of 30 concurrent 50.00 withdrawals succeeded from a 1,000.00 balance; 50 deposits of 1.00 added only 2.00.
- `CHECK (BalanceCents >= 0)`: last line of defense against bugs in the code; it does not prevent lost updates (each lost update writes a valid, non-negative number).
- Append-only ledger: no endpoint or service method updates or deletes `LedgerEntry` rows; a transfer writes `TransferOut` + `TransferIn` with a shared `TransferId`.
- Amount validation: > 0, at most 2 decimals, at most 10,000.00, checked before the transaction starts.
- Tests: `BankingServiceTests` (rules, rollback when the commit fails), `ConcurrencyTests` (total unchanged, no negative balance, no lost update, ledger reconciles with balances).

## Security measures

In place
- Server-side validation of every input (request shape in controllers, business rules in the service).
- EF Core only, no string-built SQL (parameterized by construction).
- One transaction per money operation; DB CHECK constraint.
- Append-only ledger.
- RFC 9457 errors with no internal detail: unexpected errors return a generic 500 and are logged; malformed JSON returns a generic message.
- CORS limited to `http://localhost:5173`, GET/POST only.
- Headers on every response, including errors: `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Content-Security-Policy`.
- HTTPS redirection; HSTS outside Development.
- Swagger UI and OpenAPI document only in Development.

Deliberately out
- Authentication and authorization: TODO(owner) (single-user simulator).
- CSRF tokens: TODO(owner) (JSON API, no cookies).
- Secrets management: TODO(owner) (there are no secrets).
- Rate limiting and idempotency keys: TODO(owner) (stretch tier).

## Patterns

Used
- Layered architecture, Dependency Injection, DTO, Service layer, Unit of Work (via `DbContext`), exception-to-ProblemDetails mapping, append-only ledger.

Considered and not used (and the force that would justify each)
- Repository: TODO(owner) (swappable persistence, heavy mocking).
- CQRS: TODO(owner) (separate read/write scaling, reporting).
- Outbox / domain events: TODO(owner) (notifications to other systems).
- Result pattern: TODO(owner) (exceptions on a hot path).
- MediatR: TODO(owner) (many handlers, cross-cutting pipelines).

## What I would improve for production

Each item with the trigger that would justify it. TODO(owner): rewrite.
- MySQL / Postgres with `SELECT ... FOR UPDATE`, locking rows in a fixed order (by id) to avoid deadlocks. Trigger: concurrent writers beyond one SQLite file.
- Authentication and per-user accounts. Trigger: more than one user.
- Idempotency keys on money operations. Trigger: retries from clients or networks (double submits).
- Rate limiting. Trigger: public exposure.
- CI/CD running the tests. Trigger: more than one contributor.
- Docker image. Trigger: deployment beyond a developer machine.
- Monitoring and structured logs. Trigger: running in production.
- Migrations as a deploy step instead of on startup. Trigger: more than one API instance.
