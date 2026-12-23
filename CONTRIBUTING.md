# Contributing

## Before changing code

Read [ARCHITECTURE.md](ARCHITECTURE.md). Set up as described in the [README](README.md).

## Workflow

1. Branch from `main`.
2. Write a failing test for the behaviour.
3. Implement it.
4. Run all three suites (see the README).
5. Update the docs that describe what changed, and add to `DEVELOPMENT_LOG.md`.
6. Open a pull request.

## Rules

- Database changes are new numbered files in `Migrations/`. Never edit one that has run.
- SQL takes parameters. Only constants from the code may be placed into SQL text.
- Every query on spa data takes the tenant ID from the token, never from the request.
- A new route needs a line in `RoleTests`; a route with an ID also needs a case in `TenancyTests`.
- A check that two requests could race goes inside the writing transaction.
- No secrets in the repository.
- Compiler warnings are errors.
