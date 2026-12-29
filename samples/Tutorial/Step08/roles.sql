-- Two roles for the company `northwind`: a clerk who keeps the master data in view and enters orders, and a
-- viewer who may only read. Run it with the site stopped: sqlite3 northwind.db < roles.sql
-- It can run again: it first removes what it wrote before.
-- The row ids have hyphens, as the framework writes them: SQLite compares them as text, and the Role form would not
-- find a row whose id is written another way.

-- #region roles
DELETE FROM st_role_grant WHERE sys_company_id = 'northwind' AND role_id IN ('Clerk', 'Viewer');
DELETE FROM st_user_role WHERE sys_company_id = 'northwind' AND role_id IN ('Clerk', 'Viewer');
DELETE FROM st_role WHERE sys_company_id = 'northwind' AND sys_id IN ('Clerk', 'Viewer');

INSERT INTO st_role (sys_company_id, sys_rowid, sys_id, sys_name) VALUES
  ('northwind', 'A0000000-0000-4000-8000-000000000001', 'Clerk', 'Order Clerk'),
  ('northwind', 'A0000000-0000-4000-8000-000000000002', 'Viewer', 'Viewer');
-- #endregion

-- #region grants
-- action: Create = 1, Read = 2, Update = 4, Delete = 8. scope: 1 = All records.
INSERT INTO st_role_grant (sys_company_id, sys_rowid, role_id, model_id, action, scope) VALUES
  ('northwind', 'A0000000-0000-4000-8000-000000000011', 'Clerk', 'MasterData', 2, 1),
  ('northwind', 'A0000000-0000-4000-8000-000000000012', 'Clerk', 'Sales', 1, 1),
  ('northwind', 'A0000000-0000-4000-8000-000000000013', 'Clerk', 'Sales', 2, 1),
  ('northwind', 'A0000000-0000-4000-8000-000000000014', 'Clerk', 'Sales', 4, 1),
  ('northwind', 'A0000000-0000-4000-8000-000000000015', 'Viewer', 'MasterData', 2, 1),
  ('northwind', 'A0000000-0000-4000-8000-000000000016', 'Viewer', 'Sales', 2, 1);

-- Link each grant to its role, so the Role form shows it there.
UPDATE st_role_grant
  SET sys_master_rowid = (SELECT r.sys_rowid FROM st_role r
                          WHERE r.sys_company_id = 'northwind' AND r.sys_id = st_role_grant.role_id)
  WHERE sys_company_id = 'northwind' AND role_id IN ('Clerk', 'Viewer');
-- #endregion

-- #region assignments
INSERT INTO st_user_role (sys_company_id, sys_rowid, sys_master_rowid, user_rowid, role_id)
  SELECT 'northwind', 'A0000000-0000-4000-8000-000000000021', r.sys_rowid, u.sys_rowid, r.sys_id
  FROM st_role r JOIN st_user u ON u.sys_company_id = r.sys_company_id
  WHERE r.sys_company_id = 'northwind' AND r.sys_id = 'Clerk' AND u.sys_id = 'clerk';

INSERT INTO st_user_role (sys_company_id, sys_rowid, sys_master_rowid, user_rowid, role_id)
  SELECT 'northwind', 'A0000000-0000-4000-8000-000000000022', r.sys_rowid, u.sys_rowid, r.sys_id
  FROM st_role r JOIN st_user u ON u.sys_company_id = r.sys_company_id
  WHERE r.sys_company_id = 'northwind' AND r.sys_id = 'Viewer' AND u.sys_id = 'viewer';
-- #endregion
