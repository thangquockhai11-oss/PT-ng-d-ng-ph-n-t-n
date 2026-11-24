# Database Design

**Target schema status:** Undetermined. The correct assignment was not provided. The ERD and details below describe the existing EF Core model and initial migration only; they are not a proposed replacement schema.

## Current entities

| Entity/table | Current attributes and rules |
|---|---|
| `Users` | `Id` PK; required `FullName` (100), `Email` (150, unique index), `PasswordHash`, integer `Role`, `CreatedAt` |
| `Categories` | `Id` PK; required `Name` (100, unique index); nullable `Description` (500) |
| `Tickets` | `Id` PK; required `Title` (200), `Description`, integer `Status` and `Priority`, `CreatedAt`, nullable `UpdatedAt`/`ResolvedAt`, required creator FK, nullable assigned-user and category FKs |
| `TicketHistories` | `Id` PK; required ticket and changed-by FKs, required `Action` (200), nullable `Note` (1000), nullable old/new integer status, `ChangedAt` |

## Current relationships and cardinality

- A user may create many tickets; each ticket has one required creator. Deleting the creator is restricted.
- A user may be assigned many tickets; each ticket has zero or one assigned user. Deleting an assigned user sets the FK to null.
- A category may contain many tickets; a ticket has zero or one category. Deleting a category sets the FK to null.
- A ticket has many history rows; each history row belongs to one ticket. Deleting the ticket cascades to history rows.
- A user may create many history rows; each history row has one changed-by user. Deleting that user is restricted.

```mermaid
erDiagram
    USERS ||--o{ TICKETS : creates
    USERS o|--o{ TICKETS : assigned_to
    CATEGORIES o|--o{ TICKETS : categorizes
    TICKETS ||--o{ TICKET_HISTORIES : has
    USERS ||--o{ TICKET_HISTORIES : changes
```

## Current indexes and constraints

- Unique indexes: `Users.Email`, `Categories.Name`.
- Additional indexes: ticket status, priority, creation time, creator, assignee, category; history ticket, actor, and change time.
- The initial migration defines the tables, foreign keys, delete behaviors, and indexes above.

## Database verification limits

Only source configuration, EF model configuration, and migration files were inspected. No database connection was attempted, no database/data inventory was performed, and no migration was applied. Database existence, contents, and backup status are unknown.

## Target design

Entities, attributes, identifiers, relationships, constraints, indexes, soft deletion, and transaction rules must be derived from the correct assignment. Do not carry forward `Ticket`, `Category`, or `TicketHistory` solely because they exist in the old model. Inspect and back up any actual database before making migration or schema changes.
