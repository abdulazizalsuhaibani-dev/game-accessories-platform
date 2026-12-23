# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

A monorepo holding both halves of a game-accessories e-commerce platform:

- **`backend/`** — ASP.NET Core 8 Web API over PostgreSQL (EF Core), port 5125.
- **`frontend/`** — React 18 storefront (Create React App, Tailwind + MUI),
  port 3000, bilingual EN/AR with RTL and multi-currency.

A third directory, **`lambdas/`**, holds two .NET 10 AWS Lambdas for the AWS demo
only. They compile some files straight out of `backend/src/` (message format, mail
templates, sale rule), so changing one of those changes them too. See
[`lambdas/README.md`](lambdas/README.md).

The two halves are independent applications sharing a repository and nothing else —
no workspace tooling, no root `package.json`, no shared code, no unified build.
The only contract between them is the REST API. Treat a change to one half as
affecting the other **only** where it crosses that HTTP boundary.

## Start here

**This file is the only CLAUDE.md in the repository.** Per-half `CLAUDE.md`
files used to exist and were deliberately removed, so there is no deeper
document to defer to — read the code for anything not covered here.

The shape of each half, in one line apiece:

- **`backend/`** — a four-layer flow, controller → service → repository →
  `DatabaseContext`, with hand-written DI registration in `Program.cs`,
  `CustomException` plus `ErrorHandlerMiddleware` for error responses, and JWT
  auth with ownership checks in `AuthorizationUtils`.
- **`frontend/`** — `App.js` owns nearly all cross-page state, checkout is a
  three-call chain, `useStoreSettings` provides i18n/currency/RTL, and the
  "Arcade" design system's tokens must agree across `tailwind.config.js`,
  `src/index.css` and `src/theme/arcadeTheme.js`.

## Commands

Always run these from inside the relevant subdirectory, never the repo root.

```bash
cd backend  && dotnet build      # 0 errors; ~78 pre-existing nullable warnings are the baseline
cd backend  && dotnet run        # http://localhost:5125, Swagger at /swagger
cd frontend && npm install
cd frontend && npm start         # http://localhost:3000
cd frontend && npm run build
```

## Verification

**Neither half has usable tests**; only `lambdas/Tests` works. The backend has no test
project. The frontend's `npm test` is broken — CRA 5's jest cannot parse axios
v1's ESM build, so the suite fails to load, and the only test file is the stock
CRA smoke test asserting a link that no longer exists. Never cite `npm test` as
evidence that anything works.

Verify with `dotnet build` and `npm run build`, and by exercising the affected
screen or endpoint by hand.

## Cross-cutting concerns

These are the seams where the two halves are coupled. Changing one side without
the other breaks the app:

- **The API origin** lives in exactly one place on the frontend:
  `API_BASE` in `frontend/src/api.js`. Every component imports it; never write a
  URL inline. It points at the deployed Render API by default; setting
  `REACT_APP_API_BASE` at build time overrides it, for a local backend or the AWS
  demo.
- **Routes are PascalCase** — `/api/v1/Products`, `/api/v1/Users`,
  `/api/v1/Orders`, `/api/v1/Reviews`. Both READMEs document lowercase paths and
  both are stale. Read the controller.
- **Outbound mail has two modes.** By default the API queues it in memory and runs
  both background services itself, as on Render. With `Sqs:EmailQueueUrl` set, it
  writes to SQS, registers neither, and the Lambdas do that work.
- **CORS is an allowlist** hardcoded in `backend/src/Program.cs`. A new frontend
  origin requires editing it there.
- **`Order.Address` is capped at 100 characters** on the entity and the DTO, and
  `[ApiController]` rejects longer values with a 400 before the service runs.
  The frontend composes its address line from several fields plus courier notes,
  so this limit is easy to trip from checkout.
- **`GET /api/v1/Products` returns `{ products, productsCount }`** where
  `productsCount` is counted against the same search and filters as the page,
  so it does drive filtered pagination. `CountProductsAsync()` — the no-argument
  overload — is still the whole-table count; do not confuse the two.

## Local setup and deployment

See [`README.md`](README.md) for the one gitignored file a fresh clone must
recreate (`backend/appsettings.json`), how to bootstrap the first admin in
Postgres, and the Render **Root Directory** setting each of the two services
needs now that both live in one repository.

`backend/Migrations/` **is** committed, and `Program.cs` applies any pending
migration on startup — locally and in the deployed container alike — unless
`Database:MigrateOnStartup` is `false`, which is for a deployment that runs
`dotnet Backend.dll --migrate` as its own step. Either way a schema change ships
with the code that needs it, in the same deploy, and a migration must never be
added without the code that goes with it.
