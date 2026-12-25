# TriMatch

> **Note:** this is a demonstration project, built for my portfolio. It is not a commercial product, and all data is fictional.

Three-way matching for accounts payable: before a supplier invoice is approved, it is compared with the **purchase order** (what was ordered, at what price) and the **goods receipts** (what actually arrived). A clean invoice is approved automatically; anything else goes to Finance with the differences spelled out.

**Stack:** C#, .NET 9, ASP.NET Core, Entity Framework Core, SQL Server (including a hand-written T-SQL stored procedure), Angular, xUnit, Docker.

![An invoice with four discrepancies](docs/screenshots/invoice-review.jpg)
![Open liabilities per supplier](docs/screenshots/liabilities.jpg)

## Features

- **Matching rules:** quantity over what was received and not yet approved, price outside a 1% tolerance, product not on the order, wrong invoice total, duplicate invoice number.
- **Concurrency:** writes that change received or approved quantities lock the supplier row, so the same goods cannot be approved twice. Tests cover this.
- **Decisions:** Finance can approve with an override or reject, always with a comment, and every step is kept in the invoice history.
- **Roles:** Purchasing creates orders, Warehouse receives goods, Finance handles invoices (JWT).
- **Invoice prefill:** upload a file to fill the form, which a person then reviews. Text files are read by a simple rule parser. With `ANTHROPIC_API_KEY` set, PDF and text files are read through the Claude API with structured output; the file is then sent to that API. The automated tests never call it.
- **Report:** open liabilities per supplier, from `dbo.usp_OpenLiabilities`.

## Run it

You need the .NET 9 SDK, Node.js and Docker.

```bash
cp .env.example .env          # then set your own SA password in .env
docker compose up -d
set -a; source .env; set +a
dotnet run --project src/TriMatch.Api
```

In a second terminal:

```bash
cd web
npm install
npm start
```

Open http://localhost:4200. Demo users (password `Demo123!`): `purchasing@trimatch.test`, `warehouse@trimatch.test`, `finance@trimatch.test`.

To try the matching, sign in as Finance, open a new invoice, upload `samples/invoice-match.txt` or `samples/invoice-mismatch.txt` and choose order PO-1001.

On Apple Silicon, SQL Server runs under emulation and takes a while to start.

## Tests

```bash
dotnet test                              # needs the SQL Server container running
cd web && npm test -- --watch=false
```

## Layout

- `src/TriMatch.Domain`: entities and the matching engine, with no database or web dependencies
- `src/TriMatch.Api`: REST API, EF Core migrations, seed data
- `tests/TriMatch.Tests`: unit tests for matching, integration tests against SQL Server
- `web`: Angular frontend

## Not included

Payments, partial credit notes, multiple currencies and taxes.
