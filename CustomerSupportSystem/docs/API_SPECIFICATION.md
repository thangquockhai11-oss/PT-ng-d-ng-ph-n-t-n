# API Specification

**Target API status:** Unknown until the correct assignment is supplied. The endpoint list below is an inventory of controller routes in the existing application, not an approved target contract. DTO validation and controller attributes are the source for the summarized behavior.

| Method | URL | Current behavior | Authentication/role | Observed responses |
|---|---|---|---|---|
| POST | `/api/auth/register` | Register a user; code assigns `Customer` | Anonymous | 201; 400 validation/input; 409 duplicate email |
| POST | `/api/auth/login` | Authenticate and return JWT | Anonymous | 200; 401 invalid credentials/input |
| GET | `/api/auth/me` | Return current user's profile | Authenticated | 200; 401 invalid/missing user ID claim; 404 user missing |
| GET | `/api/categories` | List categories | Anonymous | 200 |
| GET | `/api/categories/{id}` | Get category | Anonymous | 200; 404 |
| POST | `/api/categories` | Create category | Admin | 201; 400 validation; 409 duplicate name |
| PUT | `/api/categories/{id}` | Update category | Admin | 200; 400 validation; 404; 409 duplicate name |
| DELETE | `/api/categories/{id}` | Delete category | Admin | 200; 404 |
| POST | `/api/tickets` | Create ticket for current customer | Customer | 201; 400 validation or missing category |
| GET | `/api/tickets/my` | List current customer's tickets | Customer | 200 |
| GET | `/api/tickets` | List all tickets | Admin | 200 |
| GET | `/api/tickets/assigned` | List tickets assigned to current agent | Agent | 200 |
| GET | `/api/tickets/{id}` | Get ticket if caller is Admin, creator Customer, or assigned Agent | Authenticated plus resource check | 200; 401; 403; 404 |
| PUT | `/api/tickets/{id}` | Update own ticket while status is `New` | Customer plus owner check | 200; 400 validation/missing category; 403; 404; 409 |
| PUT | `/api/tickets/{id}/assign` | Assign ticket to an Agent | Admin | 200; 400 missing agent; 404; 409 resolved ticket |
| PUT | `/api/tickets/{id}/status` | Change status following controller transition checks | Admin or Agent; Agent must be assignee | 200; 400 invalid transition; 403; 404 |
| PUT | `/api/tickets/{id}/priority` | Change ticket priority | Admin | 200; 404 |

The controller uses request DTOs for auth, category, and ticket operations. ASP.NET Core `[ApiController]` supplies model validation responses for annotated invalid request values. Response envelopes are not fully consistent across endpoints. No target endpoint, authentication scheme, role, DTO, or error contract can be selected from the missing assignment.

## Contract gate

After receiving the assignment, identify whether a Web API is required and replace or adapt this inventory into the target contract. Do not use the current routes as requirements by default.
