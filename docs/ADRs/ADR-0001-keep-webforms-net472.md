# ADR-0001: Keep ASP.NET Web Forms on .NET Framework 4.7.2 as the UI and host

- Status: **Accepted** (approved 2026-11-28)

## Context
The repo is an ASP.NET Web Application (Web Forms), net472, packages.config, IIS Express. The spec (§22.1) requires keeping it and forbids migrating without an ADR.

## Decision
Keep Web Forms as the only UI. Put business logic in separate class libraries (Domain, Application, Infrastructure, AI) so that code-behind stays thin and testable. New libraries are SDK-style projects targeting `net472` (or `netstandard2.0` for pure domain code), built with Visual Studio MSBuild.

## Consequences
+ No migration risk. Template conventions (FriendlyUrls, master pages, bundling) are preserved.
+ Domain logic becomes unit-testable.
− Web Forms is in maintenance mode, so modern UI patterns are harder. Async pages need `Async="true"` + `RegisterAsyncTask`.
− Every new page or file must be registered in `Regtech.csproj`.

## Alternatives rejected
ASP.NET Core/Blazor/React rewrite: no business case yet, and the spec forbids it without approval.
