# shyft. — User Roles

The four roles in shyft., for the SRS. Every page and permission in the app follows these rules.

## 1. Employee
A regular staff member who uses shyft. to file and track their own requests.

- **Responsibilities:** file accurate Leave, Overtime and Undertime requests with complete dates, times and reasons; revise and resubmit returned requests; cancel requests they no longer need.
- **Can:** view and update their own profile, view their leave balances, submit and cancel requests, see each request's status, remarks and history, and receive notifications.
- **Cannot:** see other employees' records, approve any request (including their own), or change leave credits.

## 2. Department Head
The supervisor of one department. They check whether a request fits the department's schedule and workload, then recommend a decision to HR.

- **Responsibilities:** review requests from their department, recommend approval or rejection, return incomplete requests, and monitor who is on leave in their team.
- **Can:** do everything an Employee can, plus view their department's employees, requests and leave calendar, recommend approval, recommend rejection (reason required), or return a request for revision (reason required).
- **Cannot:** make the final decision, see other departments' records, change leave credits, or manage accounts. Their own requests skip their review and go straight to HR.

## 3. HR Personnel
The final decision-maker on requests and the keeper of leave policy and credits.

- **Responsibilities:** check each request against leave credits, company policy and employee records, then make the final decision; manage leave types and credit allocations; produce HR reports.
- **Can:** do everything an Employee can, plus view all employees' requests and balances, Approve, Reject (reason required) or Return requests, add leave types, and adjust employees' yearly credits. Leave credits are deducted only when HR approves.
- **Cannot:** decide their own request (another HR user must), change system settings, or create accounts and assign roles. All HR actions are recorded in the activity log.

## 4. System Administrator
The technical manager of the system. They control who can access shyft. and how departments are set up, but take no part in approving requests.

- **Responsibilities:** create and maintain user accounts, keep departments and their heads up to date, and monitor system activity for accountability.
- **Can:** create accounts, assign roles (Employee, HR, Admin), activate or deactivate accounts, add departments, assign or remove department heads, and view the full activity log.
- **Cannot:** approve, reject, recommend or return requests, or change leave credits. All Admin actions are recorded in the activity log.

## How the roles work together
An Employee submits a request, the Department Head recommends, HR makes the final decision, and the Employee is notified. The Admin works separately: their department-head assignments decide which Department Head reviews each request. If a department has no head, its requests go straight to HR.

The idea behind this is **separation of duties**: no single person can both request and approve, and the person who manages accounts never decides requests. Each "Can" is an `[Authorize(Roles = "...")]` action, and each "Cannot" is blocked on the server, not just hidden in the page.
