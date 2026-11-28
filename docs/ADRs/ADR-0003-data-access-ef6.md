# ADR-0003: Data access with Entity Framework 6.5 on SQL Server

- Status: **Proposed** (2026-11-28)

## Context
EF Core 11 targets net11.0 only and cannot run on net472. The spec asks for migrations under source control, UTC timestamps, RowVersion, and decimal precision.

## Decision
Use EntityFramework 6.5.2 + Microsoft.EntityFramework.SqlServer 6.5.2 (Microsoft.Data.SqlClient provider), with code-first migrations, in `Regtech.Infrastructure`. Use Dapper 2.1 for read-heavy analytics queries. Local DB: `ReguAudit` on the local `MSSQLSERVER` instance, with Windows auth. The connection string goes in a git-ignored config include.

## Alternatives
- DbUp + hand-written SQL scripts + Dapper: more control over SQL Server features (RLS, temporal tables) and a less magical setup, but more code. Reasonable if you prefer SQL-first.
- EF Core 3.1 (netstandard2.0): out of support. Rejected.

## Consequences
EF6 is stable but receives few new features. Row-Level Security and append-only grants will be added as raw SQL in migrations.
