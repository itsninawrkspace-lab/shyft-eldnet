-- =====================================================================
-- Shyft: clear all test data, keep only the System Administrator
-- Run in MySQL Workbench on: employmentleaveandovertimemanagementdb
--
-- KEEPS:   the Admin account (and its role), roles, account_status,
--          request_status, civil_status, decision_reason, leave_type,
--          holiday, app_setting, department, position
-- DELETES: every other user (Employees, HR, Dept Heads), their employee
--          records, leave credits/balances, all leave/OT/UT requests,
--          documents, request history, messages, replies, preferences
--          and the activity log
--
-- BACK UP FIRST: Server > Data Export > Export to Self-Contained File.
-- Stop the app (dotnet run) before running this.
-- =====================================================================

USE employmentleaveandovertimemanagementdb;
SET SQL_SAFE_UPDATES = 0;   -- Workbench blocks DELETE without a key otherwise

-- ---------- Step 1: find the Admin --------------------------------------
SET @admin = (SELECT ur.USER_ID
              FROM user_role ur JOIN role r ON r.ROLE_ID = ur.ROLE_ID
              WHERE r.ROLE_NAME = 'Admin'
              LIMIT 1);
SET @admin_emp = (SELECT EMP_ID FROM employee WHERE USER_ID = @admin LIMIT 1);

-- CHECK: this must show your admin's email. If it shows nothing, STOP.
SELECT USER_ID, USER_EMAIL, USER_FNAME, USER_LNAME FROM user_account WHERE USER_ID = @admin;

-- ---------- Step 2: delete (children first, then parents) ---------------
-- If @admin is empty, "<> @admin" matches nothing, so no account is deleted.
START TRANSACTION;

DELETE FROM request_history;
DELETE FROM leave_document;
DELETE FROM leave_request;
DELETE FROM overtime_request;
DELETE FROM undertime_request;

DELETE FROM leave_balance
 WHERE CREDIT_ID IN (SELECT CREDIT_ID FROM (SELECT CREDIT_ID FROM leave_credit
                                            WHERE NOT (EMP_ID <=> @admin_emp)) x);
DELETE FROM leave_credit WHERE NOT (EMP_ID <=> @admin_emp);

DELETE FROM contact_reply;
DELETE FROM contact_message;
DELETE FROM activity_log;

DELETE FROM user_preference WHERE USER_ID <> @admin;
DELETE FROM user_preference WHERE PREF_NAME LIKE 'Read:%';   -- old "opened" marks

DELETE FROM employee     WHERE USER_ID <> @admin OR (USER_ID IS NULL AND @admin IS NOT NULL);
DELETE FROM user_role    WHERE USER_ID <> @admin;
DELETE FROM user_account WHERE USER_ID <> @admin;

COMMIT;

-- ---------- Step 3: restart the ID counters ------------------------------
-- MySQL uses (highest ID still in the table) + 1, so emptied tables start at 1.
ALTER TABLE request_history   AUTO_INCREMENT = 1;
ALTER TABLE leave_document    AUTO_INCREMENT = 1;
ALTER TABLE leave_request     AUTO_INCREMENT = 1;
ALTER TABLE overtime_request  AUTO_INCREMENT = 1;
ALTER TABLE undertime_request AUTO_INCREMENT = 1;
ALTER TABLE leave_balance     AUTO_INCREMENT = 1;
ALTER TABLE leave_credit      AUTO_INCREMENT = 1;
ALTER TABLE contact_reply     AUTO_INCREMENT = 1;
ALTER TABLE contact_message   AUTO_INCREMENT = 1;
ALTER TABLE activity_log      AUTO_INCREMENT = 1;
ALTER TABLE user_preference   AUTO_INCREMENT = 1;
ALTER TABLE employee          AUTO_INCREMENT = 1;

SET SQL_SAFE_UPDATES = 1;

-- ---------- Step 4: check ------------------------------------------------
SELECT 'user_account' AS tbl, COUNT(*) AS rows_left FROM user_account
UNION ALL SELECT 'employee',        COUNT(*) FROM employee
UNION ALL SELECT 'leave_request',   COUNT(*) FROM leave_request
UNION ALL SELECT 'overtime_request',COUNT(*) FROM overtime_request
UNION ALL SELECT 'undertime_request',COUNT(*) FROM undertime_request
UNION ALL SELECT 'request_history', COUNT(*) FROM request_history
UNION ALL SELECT 'activity_log',    COUNT(*) FROM activity_log
UNION ALL SELECT 'department',      COUNT(*) FROM department;
-- Expect: user_account 1, department unchanged, the rest 0 (employee 0 or 1).
