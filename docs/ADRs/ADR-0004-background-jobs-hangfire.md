# ADR-0004: Durable background work with Hangfire (SQL Server storage)

- Status: **Accepted** (approved 2026-11-28)

## Context
OCR, extraction, imports, analytics and agent runs are long-running. In Web Forms, `HostingEnvironment.QueueBackgroundWorkItem` is not durable: work is lost on app-pool recycle.

## Decision
Use Hangfire.Core / Hangfire.SqlServer 1.8.25 (net46 / netstandard2.0), hosted in the web app via OWIN for development. It can be moved to a Windows Service in production. Jobs are idempotent, record their state in domain tables, and run under a service identity carrying the initiating user's tenant scope. The dashboard is restricted to Platform Admins or disabled.

## Consequences
Adds the OWIN startup pipeline, which is also needed for Identity/OIDC (decision D3). Job storage tables live in a `hangfire` schema.

Implementation note: not implemented in Phase 1. It arrives with the first long-running workload (Phase 4 extraction).
