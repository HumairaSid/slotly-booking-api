# Slotly

A multi-tenant booking API with deposit payments for appointment-based schools (dance, driving).

A customer holds a slot, pays a deposit through a fake payment provider, and the booking is confirmed. The domain is deliberately small so the engineering is the focus.

> **Status: work in progress.** This is a portfolio project built in the open, test-first, one small slice at a time. The [Status](#status) section lists exactly what exists today.

## Design goals

- **A slot can never be double-booked.** Enforced by the database, not just application code.
- **Events are never lost or duplicated in effect.** Transactional outbox and inbox.
- **Retries and duplicate requests are safe.** Idempotency keys on POST.

## Tech stack

.NET 10 / C# 14, ASP.NET Core minimal APIs, PostgreSQL, EF Core + Npgsql, FluentValidation, Serilog, xUnit, Testcontainers, NetArchTest, GitHub Actions, Docker.

## Architecture

- One deployable app, organised as **vertical slices** (command, validator, handler and endpoint together). No MediatR, generic repository or mapper library.
- Four feature areas, one Postgres schema each: **Scheduling**, **Booking**, **Payments**, **Notifications**.
- A shared **Platform** layer for cross-cutting concerns: tenancy, validation, logging, error handling, outbox, inbox, idempotency.
- Areas communicate only through events or small read-only interfaces. Boundaries will be enforced by architecture tests.

```
POST /bookings
  -> Txn A: Held booking + outbox event
  -> Payments: pending payment + PSP intent
  -> Fake PSP sends a signed webhook
  -> Txn C: verify HMAC, dedupe, record payment
  -> Txn D: Held -> Confirmed
  -> Notifications: stub email
```

## Key decisions

| Concern | Approach |
|---|---|
| Double-booking | Postgres exclusion constraint (`btree_gist`) on instructor + `tstzrange`, so overlapping bookings of different lengths are also rejected. Violation maps to `409`. |
| Idempotency | `Idempotency-Key` per tenant plus request hash, stored in the same transaction as the booking. |
| Messaging | Outbox written in the same transaction as state changes; at-least-once delivery, effectively-once processing via inbox. |
| Races | Guarded updates and a version token; state machines are forward-only. |
| Tenancy | SHA-256 hashed API key, constant-time comparison, EF global query filter. |
| Errors | RFC 9457 Problem Details. |
| Time | `TimeProvider` everywhere; all instants stored as UTC. |

## Status

**Implemented**

- Solution structure, central package management, analyzers with warnings as errors
- Platform foundations:
  - Structured JSON logging (Serilog) with correlation IDs
  - Global exception handling and Problem Details responses
  - API key tenancy (hashed key, constant-time compare)
  - FluentValidation endpoint filter
  - Liveness and readiness health endpoints
- Scheduling persistence context with tenant-scoped query filters and PostgreSQL mapping
- Booking domain model with enforced state transitions
- `CreateBooking` request contract and validator

**Next**

- Database migrations and the PostgreSQL exclusion constraint
- Booking hold endpoint, with a 50-way concurrency test
- Idempotency, outbox, inbox and dispatcher
- Payments, fake PSP and signed webhooks
- Expiry and race handling, Notifications
- CI pipeline, Dockerfile, ADRs, demo

## Running locally

Requires the .NET 10 SDK.

```bash
dotnet run --project src/Slotly.Api
```

Then open `http://localhost:5207/health/live`.

## Project layout

```
src/Slotly.Api/
  Features/       Scheduling, Booking, Payments, Notifications
  Platform/       Tenancy, Http, Validation, shared infrastructure
  Persistence/
tests/
  Slotly.UnitTests/
  Slotly.IntegrationTests/
```

## Out of scope for v1

Deployment/CD, UI, real authentication, real payment provider or email, message broker, reconciliation worker, OpenTelemetry, rate limiting, API versioning, background cleanup jobs, admin dead-letter tooling. These would be the next steps for a production system.