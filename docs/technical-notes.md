# Technical notes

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
- They do HTTP only: bind the request, call the service, return the result. `[ApiController]` rejects badly shaped requests with 400 before the action runs; actions are one line and contain no try/catch.
- **Why Controllers and not Minimal APIs.** Both are fully supported in ASP.NET Core and either would work for these five endpoints, so this is a choice about structure, not capability. I chose Controllers because:
  - responsibilities are split in a way that is easy to see: one controller per resource, and each action only routes, binds and returns. Rules and transactions live in the service and persistence in the `DbContext`, so a new endpoint has an obvious home and a reviewer can follow a request from top to bottom;
  - routing, binding, validation and response types are declared with attributes in one place, and `[ApiController]` returns 400 for bad requests without hand-written code (Minimal APIs have been catching up here, so this is not decisive);
  - it holds up as the code base grows: filters, versioning and shared conventions have a standard home as endpoints and developers multiply, and it is the style most .NET teams already maintain. This is about maintainability, not throughput. There is no meaningful performance difference at this size, and this app's real scaling limit is SQLite's single writer (see Limits).
- Trade-off: more ceremony and more files than Minimal APIs, which have slightly less overhead (irrelevant at this size) and suit very small services. For a tiny service with a handful of endpoints and no shared filters I would consider Minimal APIs with endpoint groups.

Service (`Services/BankingService.cs`)
- `BankingService` owns every money rule and every transaction. For each operation it validates the amount, opens the transaction, loads the account(s), checks the rules, updates the balances, appends the ledger rows and commits. It returns DTOs, so entities never leave the service. It is registered as scoped, so every request gets its own `DbContext`; requests are kept apart by the database write lock, not by shared state in the service.
- Business-rule failures are thrown as domain exceptions (`InvalidAmountException`, `AccountNotFoundException`, `InsufficientFundsException`, `SameAccountTransferException`) that know nothing about HTTP.
- Amount rules live in `Money`, which also converts between decimal dollars and whole cents. The cap is checked before multiplying by 100, so a huge value cannot overflow before it is rejected.

Persistence (`Data/AppDbContext.cs`, `Domain/`)
- `AppDbContext` is the only code that knows about the database. It defines two entities, `Account` (name and balance in whole cents) and `LedgerEntry` (one row per movement), and puts the safety rules in the schema: `CHECK (BalanceCents >= 0)`, a foreign key from each ledger row to its account that cannot cascade deletes, and an index on `(AccountId, Id)` that serves the history query. The ledger `Type` is stored as text so it is readable in a database browser.
- Migrations are applied automatically at startup, so `dotnet run` creates and seeds `atm.db` on a fresh checkout (a deploy step in production; see the production list). The two accounts are seeded with a fixed timestamp so the migration does not change on every build.

Database diagram (the whole schema is these two tables):

```mermaid
erDiagram
    Account ||--o{ LedgerEntry : "has"

    Account {
        int Id PK
        string Name "max 50 characters"
        long BalanceCents "CHECK BalanceCents >= 0"
        datetime CreatedAt "UTC"
    }

    LedgerEntry {
        long Id PK "history is ordered by this"
        int AccountId FK "index on AccountId, Id"
        string Type "Deposit, Withdrawal, TransferIn or TransferOut"
        long AmountCents "always positive"
        long BalanceAfterCents "balance right after this movement"
        guid TransferId "nullable, shared by the two rows of a transfer, not a foreign key"
        datetime CreatedAt "UTC"
    }
```

Errors (`Errors/BankingExceptionHandler.cs`)
- `BankingExceptionHandler` is the single place where exceptions become HTTP responses, written as RFC 9457 ProblemDetails. Business-rule exceptions keep their message, which is safe for clients to see; anything unexpected becomes a generic 500 with no message or stack trace, and the details go to the log.
- Errors that are not exceptions (an unknown route, a wrong method) also come back as ProblemDetails through `UseStatusCodePages`. Malformed JSON gets a generic 400 message, so the parser's text, which can name internal types, is never shown. The security headers are added just before the response is sent, because the exception handler clears headers when it rewrites a response.
- Business-rule exceptions -> RFC 9457 ProblemDetails: invalid amount / same-account transfer 400, unknown account 404, insufficient funds 422, anything else a generic 500.

## Key decisions

| Decision | Alternative | Why | Trade-off |
|---|---|---|---|
| Controller -> Service -> DbContext | Repository + Unit of Work classes | `DbContext` already is both: a `DbSet` is a repository and `SaveChanges` is the unit of work, so wrapping it adds files and indirection without a capability I need. The app supports a single database (SQLite), and EF Core already abstracts the database provider, so a repository built to cope with several engines or technologies would be solving a problem that does not exist here. | Services depend on EF Core directly, so swapping the persistence technology (for example EF Core for Dapper) or mocking data in tests is harder. I test against a real temporary SQLite file instead of mocks. |
| Controllers | Minimal APIs / vertical slices / CQRS-lite | Responsibilities are easy to see (one controller per resource); attributes give routing, binding and automatic 400s; scales with code size and team conventions | More ceremony and files; Minimal APIs are lighter for tiny services |
| Stored balance + append-only ledger | Balance only; derived balance (SUM of entries); double-entry; event sourcing | Fast reads, CHECK on the balance, history and audit, reconcilable (see Money integrity) | Two things to keep consistent (one transaction); append-only is enforced by code, not by the database |
| One `BankingService` | `AccountService` + `TransferService` | Deposit, withdraw and transfer share the same transaction pattern and helpers, so one class keeps them side by side and the whole flow reads in one file (about 100 lines). | The class grows with every feature. I would split it by use case (queries vs commands) once it no longer fits on a screen or two people touch it. |
| SQLite file | MySQL / Postgres | Runs with `dotnet run` alone: no Docker and no database server for the reviewer. The brief allowed any engine, and fully ACID transactions are all this app needs. | One writer at a time, no row locks, no stored procedures, fewer types, and it is not the interviewer's engine (MySQL). Production would use MySQL or Postgres. |
| Integer cents (`long`) | `decimal` column | SQLite stores `decimal` as text, so the database cannot safely compare, sum or `CHECK` it. Whole cents are exact (no floating-point error) and allow `CHECK (BalanceCents >= 0)`. | A conversion at the boundary (`Money.ToCents` and `FromCents`) is one more thing to get right. The API still speaks decimals with two places. |
| IMMEDIATE transaction | Optimistic concurrency (`Version` column + retry/409) | One line and no retry logic: the write lock is taken before the balance is read, so two operations cannot read the same balance. Proven by `SqliteLockingTests` and `ConcurrencyTests`. | All writes queue behind each other, even on unrelated accounts. Optimistic concurrency scales better with many writers, but needs a version column, a retry loop and a 409 path, which is more to build and explain for a single-user app. |
| Rules in the service | Stored procedures | All rules and transactions are plain C# in one place: versioned with the code, covered by ordinary tests, and readable top to bottom in `BankingService`. Here, splitting them into the database would spread the rules over two places, and SQLite has no stored procedures anyway. On MySQL in production I would move the money movement itself into a stored procedure (see the production list). The database still guards the most important invariant with a `CHECK` and a foreign key. | Several statements per operation instead of one call, so more round trips (irrelevant on a local file). The rules only apply to data that goes through the API; anyone writing to the database directly bypasses them, which is why the `CHECK` constraint stays. |
| Exceptions + one handler | Result pattern | Business-rule failures (invalid amount, unknown account, insufficient funds) are rare, expected exceptions. The service stays a straight line of code, and throwing inside the open transaction rolls it back when the transaction is disposed. One handler (`BankingExceptionHandler`) maps each exception type to an HTTP status and writes the body as RFC 9457 ProblemDetails (the standard `application/problem+json` error format), so every error has the same shape and controllers have no try/catch. Anything unexpected becomes a generic 500 with the details only in the log. | Exceptions cost more than return values and do not show up in method signatures, so a caller cannot see which failures to expect. A Result type makes failures explicit and avoids exceptions for control flow, which matters on hot paths; here it would add a type and unwrapping code to every call. |
| 422 for insufficient funds | 400 / 409 | The request is well formed and the amount is valid, but it breaks a business rule given the current balance, so it is not a 400 (malformed or invalid input). 409 suggests a conflicting concurrent change, and the write lock prevents those. | 409 is also defensible for "not enough money", so this is a convention more than a rule. Invalid amounts return 400 and insufficient funds returns 422, a split that API clients have to know. |
| History ordered by `Id` | Ordered by `CreatedAt` | `Id` is strictly increasing in insertion order, even when two entries get the same timestamp (the same instant, or a clock adjustment), so the newest entry is always first. The index on `(AccountId, Id)` serves this query directly. | `Id` order is insertion order, not event time. That is the same thing with one database and one writer, but not across several nodes or imported data. `CreatedAt` is still stored and returned. |
| Direct API calls with CORS | Vite dev proxy | The browser calls the API directly, so the CORS policy is really exercised: only the configured frontend origin, GET and POST, and the `Content-Type` header are allowed. A dev proxy would make both look like one origin and hide CORS problems until deployment. | The frontend needs the API address (`VITE_API_BASE_URL`), its port must match the configured origin (5173), and the HTTPS development certificate must be trusted. A proxy would remove all three. |

## Money integrity

Deposits, withdrawals and transfers all follow the same flow:

```
validate amount -> BEGIN IMMEDIATE -> read account(s) -> check rules -> update balance(s)
                -> append ledger row(s) -> SaveChanges -> COMMIT
                   (any exception: transaction disposed = ROLLBACK)
```

**The problem.** If two requests read the same balance at the same time, both can pass the "enough funds?" check and both write. The result is a lost update or an overdraft. The UI disables a form's submit button while its request is in flight, which stops a double click, but a single user can still trigger this with two browser tabs, two forms submitted at the same moment, or a direct API call.

**The lock.** SQLite has no row locks, only one write lock for the whole database file. Each operation runs in a transaction that takes that lock *before* it reads the balance (`BEGIN IMMEDIATE`, which is what `Microsoft.Data.Sqlite` does by default). A second operation waits until the first commits or rolls back, so "read, check, write" can never interleave. I did not want to assume this, so `SqliteLockingTests` proves it: while one transaction is open a second one is blocked, and it proceeds as soon as the first commits. A deferred transaction would not lock until its first write, which is exactly the case that allows two withdrawals to read the same balance.

**All or nothing.** The balance updates and the ledger rows are saved by a single `SaveChanges` inside that transaction. If anything throws before `CommitAsync`, disposing the transaction rolls everything back, so a transfer can never debit one account without crediting the other. `BankingServiceTests` covers this by making the commit fail and checking that both balances and the ledger are unchanged.

**Safety nets.**
- `CHECK (BalanceCents >= 0)` is the last line of defense against a bug in my code. It does not prevent lost updates, because a lost update still writes a valid, non-negative number. The lock does that job.
- The ledger is append-only: no endpoint or service method updates or deletes a `LedgerEntry`. Each row stores `BalanceAfterCents`, and a transfer writes a `TransferOut` and a `TransferIn` row that share a `TransferId`.
- The amount is validated (greater than 0, at most 2 decimals, at most 10,000.00) before the transaction opens, so invalid requests never take the lock.

**Why a ledger, and which kind.** The brief asks for transaction history, so every movement has to be recorded, not only the current balance. These are the ways I know to model it:

| Approach | What it is | PROS | CONS |
|---|---|---|---|
| Balance only | One mutable balance per account, no history | Simplest | No history or audit; cannot explain how a balance came to be |
| Derived balance | No balance column; balance = SUM of all entries | One source of truth, cannot drift | Every read sums the table; a CHECK constraint cannot enforce "never negative" because it cannot see other rows |
| **Stored balance + append-only ledger (my choice)** | A balance column on the account plus an immutable row per movement | Fast reads, the CHECK constraint works, history and audit for free, balance can be reconciled against the entries | Two things to keep consistent (one transaction solves this) |
| Double-entry ledger | Every movement posts a debit and a credit that sum to zero, including to internal accounts such as "cash" | Standard in real banking; strongest audit and invariant (all entries sum to zero) | More tables and concepts; overkill for two accounts |
| Event sourcing | Store only events and rebuild state by replaying them (usually with snapshots) | Full history, can replay any point in time | By far the most infrastructure; heavy for this scope |

**Why the hybrid.** It is the smallest design that gives the app what it needs: fast balance reads, a "never negative" rule enforced by the database, and a history I can prove is consistent. The balance and the ledger rows are written in the same transaction, so they cannot drift apart, and `ConcurrencyTests` checks it: starting balance plus every ledger movement equals the stored balance.

**What a ledger row holds.** Each row records the account, the `Type` (Deposit, Withdrawal, TransferIn or TransferOut), the `Amount` (always positive; the type says whether it adds or removes money), the `BalanceAfter` (the account's balance right after this movement), the time, and a `TransferId` shared by the two rows of a transfer. Reading the history is like reading a bank statement, and it is checkable: each row's `BalanceAfter` must equal the previous row's `BalanceAfter` plus or minus its `Amount`.

The weak points of this ledger design (seeded opening balances, append-only enforced only by code, not double-entry) are listed with their fixes in [Things I could have done better](#things-i-could-have-done-better).

**Limits.** Only one writer at a time, which is fine for a single-user simulator but would not scale. With MySQL or Postgres I would use row locks (`SELECT ... FOR UPDATE`) taken in a fixed order by id, so that a transfer A to B and one B to A cannot deadlock. SQLite cannot deadlock here, because there is only one lock and it is taken first.

**Tests.** `BankingServiceTests` (rules and rollback), `ConcurrencyTests` (total money unchanged, no negative balance, no lost update, and the ledger reconciles with the balances).

## Security measures

The app has no login, so its security comes from how the API handles input, data and errors. Each measure below names the threat it addresses and where it lives.

**In place**

| Measure | Threat it addresses | Where |
|---|---|---|
| Server-side validation of every input: required fields, route ids as integers, `limit` between 1 and 200, amount greater than 0, at most 2 decimals, at most 10,000.00 | Bad or hostile input, tampering with amounts, overflow | `[ApiController]` and the DTO attributes (`Controllers/`, `Dtos/`); amount rules in `Money` and `BankingService` |
| No hand-written SQL: EF Core only, so every value is sent as a parameter | SQL injection | `BankingService`, `AppDbContext` (there is no raw SQL anywhere in the code) |
| One transaction per money operation, with the write lock taken first | Lost updates, overdrafts, half-finished transfers | `BankingService` (see Money integrity) |
| `CHECK (BalanceCents >= 0)` | A bug in the code storing a negative balance | `AppDbContext` |
| Append-only ledger: no code path updates or deletes entries | Tampering with history | `BankingService` (enforced by code only; see Things I could have done better) |
| Errors as RFC 9457 ProblemDetails with no internal detail: business messages are shown, unexpected errors are a generic 500 (details only in the log), malformed JSON gets a generic message | Information disclosure (stack traces, internal type names) | `BankingExceptionHandler`, `Program.cs` |
| CORS limited to `http://localhost:5173`, GET and POST, `Content-Type` header only | Other websites calling the API from a user's browser | `Program.cs` (origin from `Cors:FrontendOrigin`) |
| Headers on every response, including errors: `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Content-Security-Policy` | MIME sniffing, clickjacking, referrer leaks, script or content injection if a response were ever rendered as a page | `Program.cs` (Swagger UI is exempt from the CSP) |
| HTTPS redirection, and HSTS outside Development | Traffic read or modified in transit, downgrade to HTTP | `Program.cs` |
| Swagger UI and the OpenAPI document only in Development | Exposing the API's shape in production | `Program.cs` |

**Deliberately out**

| Item | Why it is out | What it leaves open | What I would add, and when |
|---|---|---|---|
| Authentication and authorization | The brief asks for a single user with no login. | Anyone who can reach the API can use every account. Account ids are in the URL, so with several users this would be broken object-level authorization: each request would have to check that the account belongs to the caller. CORS only restricts browsers, not tools such as `curl`. | A login (for example OIDC, or ASP.NET Core Identity with JWT), accounts owned by a user, and an ownership check in the service. Trigger: more than one user. |
| CSRF tokens | There are no cookies or sessions to ride on, so a malicious page has no credential to abuse. A cross-site page can only send form-style requests without a preflight, and the API accepts JSON bodies only. | It becomes a real risk if cookie-based login is added. | Anti-forgery tokens or `SameSite` cookies if that happens. |
| Secrets management | There are no secrets: the SQLite connection string has no password and there are no keys or tokens. | Nothing to leak today. | A secret store (user-secrets locally, environment variables or a vault when deployed) once a MySQL password or any key exists. |
| Rate limiting | Stretch tier, and there is one user. | Unlimited requests. The write lock serializes them but does not limit them. | ASP.NET Core's built-in rate limiter. Trigger: public exposure. |
| Idempotency keys | Stretch tier. | The UI blocks a double click by disabling the button while a request is in flight, but nothing on the server stops a client retry, a second browser tab or a direct API call from sending the same request twice and moving money twice. The lock prevents corruption, not duplicates. | An `Idempotency-Key` header stored on the ledger rows with a unique index on (operation id, account id); a repeated key returns the original result. Trigger: automatic retries from clients or networks. |

## Patterns

**Used**

| Pattern | Where | Why |
|---|---|---|
| Layered architecture | Controllers, then `BankingService`, then `AppDbContext` | Separation of concerns: each layer has one reason to change. |
| Dependency injection | Constructor injection; `AddScoped<BankingService>` and `AddDbContext` in `Program.cs` | Loose coupling: each request gets its own service and `DbContext`, and the tests build their own. |
| DTO | `Dtos/BankingDtos.cs` | The API contract is separate from the entities, so entities never leave the service. |
| Service layer | `BankingService` | Rules and transactions live in one place, not in controllers. |
| Unit of Work (via `DbContext`) | `SaveChanges` inside an explicit transaction | All balance and ledger changes of one operation succeed or fail together. |
| Exception-to-ProblemDetails mapping | `BankingExceptionHandler` | One place turns exceptions into standard HTTP errors. |
| Append-only ledger | `LedgerEntry` | Auditable history (see Money integrity). |

**Considered and not used**

| Pattern | What it is | When I would use it | Why not here |
|---|---|---|---|
| Repository | An abstraction that hides how data is stored | Swapping the persistence technology, or keeping the domain free of EF types, or heavy mocking | `DbContext` already acts as repository and unit of work, and there is a single database. |
| CQRS | Separate models for writing and reading | Reads and writes that scale or change differently, or heavy reporting | One small model serves both, and the history query is simple. |
| Outbox / domain events | Record events in the same transaction and publish them later, reliably | Other systems must be told about transfers | There are no other consumers. |
| Result pattern | Return success or failure values instead of throwing | Failures are common, on a hot path, or must be explicit in signatures | Failures are rare, and exceptions keep the service linear with one handler. |
| MediatR (mediator) | Requests dispatched to handlers, with shared pipeline behaviors | Many use cases that share cross-cutting behavior | There are five operations, and it would add indirection that hides the flow in a short exercise. |

## Things I could have done better

Known compromises in what I built, as opposed to the production changes in the next section. For each one: why it is like this, and how I would fix it.

| Item | Why it is like this | How I would fix it |
|---|---|---|
| Opening balances bypass the ledger | The two accounts are seeded with 1,000.00 and 5,000.00 so the app is usable straight away. No ledger rows exist for those amounts, so reconciliation is "seed + movements" instead of "sum of entries" (`ConcurrencyTests` has to add the seed back). | Seed an opening-balance entry per account, or start both accounts at 0.00. Needs a new migration and about 15 test changes, so I left it. |
| Append-only is only a convention | No endpoint or service method updates or deletes ledger rows, but the database would allow it. I kept the rules in the service layer, not in database objects. | A trigger that rejects UPDATE and DELETE on the ledger table, or restricted database permissions on MySQL or Postgres. |
| Single-entry, not double-entry | A row has a `Type`, an `Amount` and a `BalanceAfter`, like a bank-statement line, but nothing offsets it: a deposit adds money to one account with no matching entry elsewhere. Double-entry posts a debit and a credit for every movement so all entries sum to zero. Only transfers have two linked rows (`TransferId`). | Internal accounts such as "cash" so every operation balances to zero, which also gives a stronger invariant to test. |
| Consistency is only checked in tests | The ledger/balance reconciliation runs in `ConcurrencyTests`, not while the app runs. | A periodic reconciliation job or an admin endpoint that compares each balance with its ledger. |
| The HTTP layer has no automated tests | Tests cover the service layer. Status codes, ProblemDetails responses, CORS and the security headers were checked by hand during development. | Integration tests with `WebApplicationFactory` against a temporary database. |
| No automated frontend tests | The brief scores the backend first and the UI is deliberately small; the forms were checked by hand. | Component tests (for example Vitest) for the forms and the error display. |
| History is only the latest N | Latest 50 by default and 200 at most, with no filters, to keep the endpoint simple. | Cursor pagination on the ledger `Id`, plus an optional date or type filter. |
| No `AGENTS.md` for AI tools | I planned a one-page `AGENTS.md` (architecture and business rules for AI assistants) as an optional step after the core, and dropped it for time. | Add `AGENTS.md` with the layering, the money rules and the "no repository" decision, so any AI tool working on the repo follows them. |
| No hook to stop AI agents from taking wrong actions | `AGENTS.md` can only ask an agent to follow the rules; nothing enforces them. I planned a Claude Code `PreToolUse` hook as a hard guardrail and dropped it for time. Here the rules were followed through instructions and my review of each step, not through enforcement. | A Claude Code hook (in `.claude/settings.json`) that blocks the wrong actions before they run, and tells the agent why: a commit message that is not `<type>: description`, committing or pushing to `main`, staging git-ignored files such as planning documents, `git push` or `gh pr create` without my approval, `gh pr create` while `dotnet test` fails, and force-pushes. It only governs AI agents, so for people I would add `commit-msg` and `pre-push` git hooks (skippable with `--no-verify`), and real enforcement would still be CI. I did not build a skill because I found no real use for one. |

## What I would improve for production

Changes for running this for real, as opposed to the compromises in the previous section. Each one comes with the situation that would justify it.

| Change | Trigger |
|---|---|
| MySQL (or Postgres) instead of SQLite, with `SELECT ... FOR UPDATE` row locks taken in a fixed order (by account id) so two opposite transfers cannot deadlock | More than one writer, or any real deployment |
| On MySQL, a stored procedure for the money movement (debit, credit and ledger rows in one call, with the locks inside it). The API's database user gets only `EXECUTE` on it and no write access to the tables, which also closes the "append-only is only a convention" gap. Validation and HTTP mapping stay in the API. Cost: rules live in two places, the procedure must be versioned with the migrations, and tests need a real MySQL. | A real MySQL deployment |
| Authentication, idempotency keys and rate limiting | See "Deliberately out" above for each trigger |
| Migrations as a deploy step instead of on startup | More than one API instance (two instances starting together would both try to migrate) |
| CI/CD that builds and runs the tests on every push | More than one contributor |
| Docker image | Deployment beyond a developer machine |
| Monitoring and structured logs | Running in production |
| Database backups | Data that matters |

