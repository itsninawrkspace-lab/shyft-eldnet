# Shyft back end plan

How to turn the front end (preview mode, sample data in memory) into the real
app on MySQL, checked against the project requirements.

## 1. What the requirements ask for, and where we stand

| Requirement | Status now | Back end work |
|---|---|---|
| Login page with authentication | Identity is set up (AccountController) | Sign in by Employee ID, block Pending/inactive accounts, role redirects |
| Data management: add, edit, view, delete | Works in preview only | Same pages, saving to MySQL |
| About / Contact | Done (preview) | Contact form saves a notification row |
| ASP.NET MVC | Yes (.NET 9) | Keep controllers thin, logic in services |
| MySQL, at least 5 tables | 7 project tables + Identity | Add 3 more (below) |
| Primary and foreign keys | Keys exist, some links missing | Add department head, reviewer links |
| Sample data | Only in PreviewStore (memory) | Seed the same people and requests into MySQL |
| Models with validation attributes | Partly | Add `[Required]`, `[StringLength]`, `[Range]`, custom date checks |
| Form validation and error messages | Done in the views | Server rules must return the same messages |
| Controllers per section, EF CRUD, redirects | Old scaffolded controllers + PreviewController | One controller per section using the DbContext |
| AJAX on at least one page (optional) | None | Live search on Employees / User Accounts |
| AI integration (optional, extra points) | None | Idea: summarise a reason or suggest a leave type |
| Testing: unit tests, UI tests, documented test cases | None | xUnit test project + a test-case document |

## 2. Database changes

The required tables are already there: `Employees`, `Departments`, `LeaveRequests`,
`OvertimeRequests`, `UnderTimeRequest`, `LeaveTypes` (plus `LeaveBalances`,
`ActivityLogs`, `SystemSettings` and the Identity tables).

What the front end needs that the database doesn't have yet:

**Departments**
- `HeadEmployeeId` (int?, FK → Employees). The front end routes requests to the head.

**LeaveRequests, OvertimeRequests, UnderTimeRequest** (same new columns on all three)
- `Status` values: `Pending`, `Pending HR Review`, `Returned`, `Approved`, `Rejected`, `Cancelled`.
  Make the column 30 characters long.
- `Recommendation` (`None`, `Recommend`, `Not Recommended`).
- `HeadReviewerId` (FK → Employees), `HeadRemarks`, `HeadReviewedAt`.
- `HrReviewerId` (FK → Employees), `HrRemarks`, `HrReviewedAt`.
- Overtime: keep `Hours` but compute it from Start/End on save.
- Undertime: `RequestedStartTime` = the time they leave; keep `RequestedEndTime` as end of shift.
- Rename the DbSet `UnderTimeRequest` → `UnderTimeRequests` (match the others).

**New tables**
1. `RequestHistory`: Id, RequestKind (Leave/Overtime/Undertime), RequestId, Action,
   Remarks, ActorEmployeeId (FK), CreatedAt. This is the "history of processed
   requests" from the system description, and it drives the timeline on the details page.
2. `Notifications`: Id, RecipientUserId (FK → AspNetUsers), Message, Link, IsRead, CreatedAt.
3. `ContactMessages` (optional): Id, Name, Email, Topic, Message, SentAt.

**Sample data**: a seeder (`Data/DbSeeder.cs`) that runs on startup when the
database is empty and adds the same accounts, departments, leave types, balances
and requests as `PreviewStore`, so the real app and the preview look the same.

## 3. The rules the back end must enforce

Copied from `docs/shyft-roles.md` and the preview code. Each one needs a unit test.

- An employee files leave only if: dates valid, start not in the past, end ≥ start,
  days ≤ remaining balance (counting pending requests), no overlap with another open
  or approved leave.
- Overtime: end after start, no overlap with another overtime that day.
  Undertime: one per day, not on a day of approved leave.
- Routing: employee in a department with a head → `Pending` (head first).
  No head, or the filer is the head → `Pending HR Review`.
- Head can Recommend / Not Recommend / Return / Reject requests from their own
  department only, never their own.
- HR makes the final Approve / Reject. Leave days are deducted **only on approval**.
- Returned requests: only the owner edits and resubmits; history keeps the return.
- Cancel: only the owner, only while Pending / Pending HR Review / Returned.
- Admin manages accounts, roles, departments; takes no part in approvals.
- Leave type delete blocked if any request or balance uses it; department delete
  blocked while anyone is in it; accounts are deactivated, never deleted.
- Every action writes a `RequestHistory` row and notifies the next person.

**Done:** these rules now live in `Services/Rules/RequestRules.cs` and
`Services/Rules/AdminRules.cs`, with no database code. The preview already uses
them, and the database version must call the same methods. 81 unit tests in
`Shyft.Tests` cover them; run them with **Test → Run All Tests** in Visual Studio.

## 4. How to build it so the views don't change

The views already take view models (`ShyftPageModels`, `ShyftAdminModels`, ...).
`PreviewStore` fills them from memory. Build a database version that returns the
**same view models**:

```
Services/
  IShyftData.cs          the methods PreviewStore has (MyLeave, SubmitLeave, Decide, ...)
  PreviewData.cs         wraps PreviewStore (keeps preview mode working)
  DbShyftData.cs         same methods, using the DbContext
```

`Program.cs` registers one or the other based on `"FrontEndPreview"`. Then the
controllers (split by section: Requests, Reviews, Hr, Accounts, Departments,
LeaveTypes) call `IShyftData`, and the pages work on either.

Retire the old scaffolded pages once their Shyft versions run on the database:
`Views/Dashboard`, `Views/Admin`, `Views/AdminTools`, `Views/Departments`,
`OvertimeRequestsController`, `UnderTimeRequestsController`, `EmployeesController`.

## 5. Order of work

| Phase | Work | Done when |
|---|---|---|
| 1. Database | Model changes + 3 new tables + one migration + seeder | `dotnet ef database update` works on a fresh database and the sample data shows in MySQL |
| 2. Accounts | Login/register on Identity, Admin accounts, departments, heads | Admin can create, approve, edit, deactivate accounts against MySQL |
| 3. Leave | File, edit, cancel, details, balance | Employee flow works on MySQL |
| 4. Overtime and undertime | File, edit, cancel | Same, for time requests |
| 5. Reviews | Head recommend/return/reject, HR approve/reject, history, notifications | Full approval path works and deducts balance on approval |
| 6. HR tools | Leave types CRUD, credits, employees list, reports | HR pages work on MySQL |
| 7. Extras | AJAX live search, AI feature, About contact saving | Optional points |
| 8. Testing | xUnit tests for section 3 rules, UI test checklist, test-case document | Every rule has a passing test and a documented case |

## 6. Splitting the work (Nina and Jessa)

Phase 1 first, by **one person**, then split:

- **Nina**: phases 3, 5 (leave + reviews: the request flow).
- **Jessa**: phases 2, 4, 6 (accounts, departments, time requests, HR tools).
- Both: phase 8 for their own parts.

Rules that avoid painful conflicts:
- **Only one person adds a migration at a time.** Say so in your chat, pull first,
  add it, push right away. Two migrations made in parallel break the snapshot file.
- Work on a branch per phase (`backend/leave`, `backend/accounts`), pull `main`
  often, and merge through a pull request on GitHub.
- Don't commit your MySQL password. Use **Manage User Secrets** in Visual Studio
  for the connection string.
