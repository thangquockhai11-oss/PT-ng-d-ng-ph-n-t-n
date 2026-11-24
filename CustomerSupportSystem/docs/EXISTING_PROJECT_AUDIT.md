# Existing Project Audit

**Reviewed:** 2026-11-24  
**Scope:** Tracked project files and source/configuration files under `CustomerSupportSystem`; generated `bin`/`obj` output was not treated as application architecture.  
**Target comparison:** The correct assignment is missing, so assignment-fit decisions are **UNVERIFIED**. No application component is marked KEEP, REPLACE, or REMOVE based on an absent specification.

| Component | Current implementation | Assignment requirement | Action |
|---|---|---|---|
| Root and nested `.slnx` files | Two solution files; one references `CustomerSupportSystem/src/...`, the nested one references `src/...` | Unknown | UNVERIFIED; resolve intended solution root after assignment review |
| `Support.API` | ASP.NET Core Web API, controllers, JWT, Swagger, EF Core SQL Server | API/auth/database requirements unknown | UNVERIFIED |
| `Support.Shared` | Shared project containing support-domain entities, enums, and authentication DTOs | Domain and sharing requirements unknown | UNVERIFIED; auth DTO namespaces currently use `Support.API` inside this project |
| `Assignment.Worker` | Generic hosted worker logs once per second; no assignment logic | Background processing requirement unknown | UNVERIFIED; current implementation is template behavior |
| `Notification.Service` | Minimal web app returning “Hello World”; references `Support.Shared` | Notification/integration requirement unknown | UNVERIFIED; current implementation is template behavior |
| `User` model and `UserRole` | User record with password hash, email, creation date, Customer/Agent/Admin enum | Target users and roles unknown | UNVERIFIED |
| `Ticket`, `Category`, `TicketHistory` and ticket enums | Customer-support ticket lifecycle, category, priority, and history | Target domain unknown; task specifically warns against assuming these are needed | UNVERIFIED; do not carry forward without assignment mapping |
| Auth DTOs/service/controller | Register, login, current-user endpoint; password hashing and JWT issuance | Authentication requirements unknown | UNVERIFIED |
| Ticket controller and DTOs | Ticket creation/read/update, assignment, status and priority changes | Functional requirements and permissions unknown | UNVERIFIED |
| Category controller and DTOs | Public listing; admin create/update/delete | Category-management requirement unknown | UNVERIFIED |
| `ApplicationDbContext` | Four DbSets; SQL Server relationships, indexes and delete behaviors | Target schema/database unknown | UNVERIFIED |
| EF migration and model snapshot | Initial schema for Users, Categories, Tickets, TicketHistories | Target schema unknown; database/data state not inspected | UNVERIFIED; preserve until database and assignment are reviewed |
| `SeedData` | Development-only bootstrap admin when configured | Seed/demo account policy unknown | UNVERIFIED |
| API configuration | Local SQL Server connection string; literal JWT signing key in `appsettings.json`; development bootstrap credentials in `appsettings.Development.json` | Required configuration/deployment model unknown | UNVERIFIED; security/configuration concern for later review |
| NuGet references | .NET 10 packages for JWT, EF Core SQL Server/Design/Tools, OpenAPI and Swashbuckle | Required framework/package versions unknown | UNVERIFIED; no package changes made |
| HTTP request file | Still contains a WeatherForecast sample request | Required endpoint examples unknown | UNVERIFIED |
| README | One-line title only | Required documentation unknown | MODIFY candidate; assignment/setup details unavailable |
| Frontend/UI | No frontend project or UI source found | Whether a UI is required is unknown | UNVERIFIED; if required, currently missing |
| Automated tests | No test project or test source found | Test expectations unknown | UNVERIFIED; if required, currently missing |
| Assignment/design docs | No project docs found before this analysis | Phase 1 documents requested by process instructions | Added the analysis package in `docs/`; target-specific decisions remain blocked |

## Current API behavior observed

The API inventory in [API_SPECIFICATION.md](API_SPECIFICATION.md) records routes and access checks found in controllers. These routes are not approved as the target API.

## Repository state and preservation

At audit time, `git status` reported 322 changed/untracked paths, predominantly generated `bin`/`obj` files. The tracked-file diff summary showed 47 changed paths and was concentrated in build output. These changes were present before the documentation edits and have not been reverted or cleaned. No migrations, database files, or application source were deleted or changed during this phase.

## Review decision

Do not remove or rebuild existing projects, models, migrations, or data until the correct assignment is supplied and the database's real data state is checked.
