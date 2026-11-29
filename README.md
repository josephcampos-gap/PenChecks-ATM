# PenChecks ATM

<!-- TODO(owner): rewrite this section in your own words (3 lines). -->
- Web ATM simulator for two bank accounts: deposit, withdraw, transfer, balances, transaction history.
- ASP.NET Core Web API (.NET 10) + EF Core + SQLite, with a Vue 3 + TypeScript frontend.
- Focus: correct money handling (no lost updates, no partial transfers, no negative balances).

## Run it

Prerequisites
- .NET 10 SDK
- Node.js 22.18+ or 24.12+ (npm included)
- A trusted HTTPS development certificate (one-time): `dotnet dev-certs https --trust`

API (terminal 1, from the repository root)

```
dotnet run --project Backend/Atm.Api --launch-profile https
```

- Listens on `https://localhost:7080` (`http://localhost:5080` redirects to HTTPS).
- Creates and migrates the SQLite file `Backend/Atm.Api/atm.db` on startup. Delete it to reset the data.

Frontend (terminal 2)

```
cd Frontend
npm install
npm run dev
```

- Open `http://localhost:5173`.

Seeded accounts

| Id | Account  | Opening balance |
|----|----------|-----------------|
| 1  | Checking | 1,000.00 USD    |
| 2  | Savings  | 5,000.00 USD    |

## Using the app

<!-- TODO(owner): rewrite as ~10 lines. -->
- Balances for both accounts are shown at the top.
- Deposit / Withdraw: pick an account, enter an amount, submit.
- Transfer: pick the source and destination accounts and an amount.
- Amount rules: greater than 0, at most 2 decimals, at most 10,000.00 per transaction; no overdraft.
- Errors from the API (for example insufficient funds) are shown under the form.
- History: pick an account to see its latest 50 movements, newest first.

## Tests

```
dotnet test Backend
```

- Service-layer tests against a temporary SQLite file: business rules, rollback on failure, and concurrency invariants.

## Links

- [Technical notes](docs/technical-notes.md): architecture, decisions and trade-offs, money integrity, security.
- API documentation (Development only): Swagger UI at `https://localhost:7080/swagger`, OpenAPI document at `https://localhost:7080/openapi/v1.json`.

## Use of AI

<!-- TODO(owner): one or two honest lines on how AI tools were used. -->
