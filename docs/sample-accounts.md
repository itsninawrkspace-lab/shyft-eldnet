# Sample accounts (front-end preview only)

These accounts exist only while `"FrontEndPreview": true` is set in `appsettings.Development.json`.
They come from `Services/PreviewStore.cs` (the prototype's sample data) and reset each time the app restarts.
They are not in the database and do not work when preview mode is off.

**Password for every sample account:** `Shyft123!` (the prototype's password, `PreviewStore.DemoPassword`).
Accounts the Admin creates or approves in the preview use the same password.

Type the Employee ID and the password on the Log in page.

## Employee ID format

| Prefix | Role |
|---|---|
| `EMP-` | Employee |
| `DH-` | Department Head |
| `HR-` | HR Personnel |
| `ADM-` | System Administrator |

An ID is given once and never changes. If the Admin later makes an Employee a Department Head, they keep their `EMP-` ID.

## Accounts

| Employee ID | Name | Role | Department |
|---|---|---|---|
| EMP-0001 | Juan Dela Cruz | Employee | IT |
| EMP-0002 | Ana Reyes | Employee | IT |
| EMP-0003 | Carlo Mendoza | Employee | IT |
| EMP-0004 | Liza Gomez | Employee | Finance |
| EMP-0006 | Rosa Tan | Employee | IT |
| DH-0001 | Ramon Aquino | Department Head | IT |
| DH-0002 | Grace Lim | Department Head | Sales |
| HR-0001 | Maria Santos | HR Personnel | Human Resources |
| HR-0002 | Joy Ramos | HR Personnel | Human Resources |
| ADM-0001 | Paolo Garcia | System Administrator | — |
| EMP-0005 | Mark Villanueva | Employee | Sales — **deactivated**, so login is refused (use it to test that message) |

## Account requests waiting for the Admin

Bea Navarro and Leo Castillo have signed up and wait on **User Accounts → Registrations**.

After logging in, the "Prototype: switch account" picker in the top bar also jumps between these accounts.
