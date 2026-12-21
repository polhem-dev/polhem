-- Two roles for the company `northwind`: a clerk who keeps the master data in view and enters orders, and a
-- viewer who may only read. Run it with the site stopped: sqlite3 northwind.db < roles.sql
-- It can run again: it first removes what it wrote before.

-- #region roles
DELETE FROM st_role_grant WHERE sys_company_id = 'northwind' AND role_id IN ('Clerk', 'Viewer');
DELETE FROM st_user_role WHERE sys_company_id = 'northwind' AND role_id IN ('Clerk', 'Viewer');
DELETE FROM st_role WHERE sys_company_id = 'northwind' AND sys_id IN ('Clerk', 'Viewer');

INSERT INTO st_role (sys_company_id, sys_id, sys_name) VALUES
  ('northwind', 'Clerk', 'Order Clerk'),
  ('northwind', 'Viewer', 'Viewer');
-- #endregion

-- #region grants
-- action: Create = 1, Read = 2, Update = 4, Delete = 8. scope: 1 = All records.
INSERT INTO st_role_grant (sys_company_id, role_id, model_id, action, scope) VALUES
  ('northwind', 'Clerk', 'MasterData', 2, 1),
  ('northwind', 'Clerk', 'Sales', 1, 1),
  ('northwind', 'Clerk', 'Sales', 2, 1),
  ('northwind', 'Clerk', 'Sales', 4, 1),
  ('northwind', 'Viewer', 'MasterData', 2, 1),
  ('northwind', 'Viewer', 'Sales', 2, 1);
-- #endregion

-- #region assignments
INSERT INTO st_user_role (sys_company_id, user_rowid, role_id)
  SELECT 'northwind', sys_rowid, CASE sys_id WHEN 'clerk' THEN 'Clerk' ELSE 'Viewer' END
  FROM st_user WHERE sys_company_id = 'northwind' AND sys_id IN ('clerk', 'viewer');
-- #endregion
