# Role and Permission Matrix

**Target status:** Undetermined. The correct assignment document was not provided, so no target roles or permissions can be approved.

## Roles found in the current code (inventory only)

| Current role | Module/operation | View | Create | Update | Delete | Special/access rule |
|---|---|---:|---:|---:|---:|---|
| Customer | Tickets | Own tickets; ticket details only when created by this user | Ticket | Own ticket while status is `New` | — | JWT role required |
| Agent | Tickets | Assigned tickets and assigned ticket details | — | Change status when assigned to this agent | — | JWT role required |
| Admin | Tickets | All tickets | — | Assign ticket; change status and priority | — | JWT role required |
| Admin | Categories | — | Category | Category | Category | JWT role required |
| Anonymous | Categories | Category list and detail | — | — | — | No authentication attribute on read routes |
| Anonymous | Auth | — | Register; login | — | — | Register assigns the current `Customer` role in code |
| Authenticated | Auth | Current user's profile (`/api/auth/me`) | — | — | — | Valid JWT required |

This is a reading of current controller attributes and checks, not a recommended or assignment-approved access policy. Other current behaviors (such as Admin access to individual ticket details) are reflected in the route logic, not inferred as broader permissions.

## Target matrix

| Target role | Module | View | Create | Update | Delete | Special permission |
|---|---|---|---|---|---|---|
| Not provided | Not provided | Unknown | Unknown | Unknown | Unknown | Awaiting correct assignment |

Rebuild this section from the assignment before implementing authorization. Do not assume the current Customer/Agent/Admin roles are required.
