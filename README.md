# PenChecks ATM

- A web ATM simulator for two bank accounts, Checking and Savings: deposit, withdraw, transfer between them, and see balances and the transaction history. It is single-user, with no login, by design.
- Backend: ASP.NET Core Web API (.NET 10), EF Core and SQLite. Frontend: Vue 3, TypeScript and PrimeVue.
- The focus is correct money handling: no lost updates, no half-finished transfers, no negative balances.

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

Open `http://localhost:5173`.

- **Balances:** a card at the top shows the current balance of each account.
- **Deposit and Withdraw:** choose an account, enter an amount, press the button.
- **Transfer:** choose the account to take money from, the account to send it to, and an amount.
- **Amount rules:** more than 0.00, at most 2 decimals, at most 10,000.00 per transaction. Withdrawals and transfers cannot take an account below zero.
- **Errors:** if the API rejects a request (for example insufficient funds), the message appears under that form. If the API cannot be reached, a banner appears at the top.
- **History:** choose an account at the bottom to see its latest 50 movements, newest first, with the date, type, amount (money going out is red with a minus sign) and the balance after each one. It updates after every operation.
- **Reset:** stop the API and delete `Backend/Atm.Api/atm.db`; it is recreated with the two starting balances on the next start.

## Tests

```
dotnet test Backend
```

- Service-layer tests against a temporary SQLite file: business rules, rollback on failure, and concurrency invariants.

## Links

- [Technical notes](docs/technical-notes.md): architecture, decisions and trade-offs, money integrity, security.
- API documentation (Development only): Swagger UI at `https://localhost:7080/swagger`, OpenAPI document at `https://localhost:7080/openapi/v1.json`.

## Use of AI

I used Claude (through Claude Code) throughout this project, the steps I followed:

1. Initially I gave guidance on the architecture and design decisions I made,
2. Then I discussed and challenged the proposed design to find potential issues and improvements, using a structured brainstorming process (the superpowers plugin for Claude Code),
3. Drafted the specification and implementation plan,
4. Wrote the code and tests in small steps so that I reviewed and corrected each part before moving on,
5. Ran a full review of the code and tests to ensure correctness and completeness,
6. Applied UI improvements, and
7. Drafted the documentation and reviewed it with Claude for accuracy and completeness.

The decisions below are ones I made or shaped. I set the architecture: a three-tier layout with a REST API built from controllers, a service layer and EF Core, and I chose not to add a repository layer because `DbContext` already provides one. I chose SQLite so a reviewer can run the app without installing anything, and I documented what I would use in production instead (MySQL, with a stored procedure for the money movement). I asked for transfers to be atomic and for pessimistic concurrency, which is why every money operation takes the SQLite write lock before it reads a balance. I proposed the security measures (server-side validation, parameterized queries, CORS, RFC 9457 error responses, exact money values, a read-only audit history), and I kept the scope small on purpose: idempotency keys, rate limiting and authentication are left out and the reasons are documented. I also challenged the arguments in the technical notes and asked for the limitations to be written down, so the weak points are visible. Claude proposed options and implementation details, for example how to take the SQLite write lock and the shape of the ledger, and I reviewed each one and accepted or changed it. I can explain and defend all of these choices.
