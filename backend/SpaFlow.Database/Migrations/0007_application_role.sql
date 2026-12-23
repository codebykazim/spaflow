-- The API's database login is a member of this role: it can use the data but not change the schema.
-- To set one up:  CREATE USER [login] FOR LOGIN [login]; ALTER ROLE spaflow_api ADD MEMBER [login];
CREATE ROLE spaflow_api;
GRANT SELECT, INSERT, UPDATE, DELETE, EXECUTE ON SCHEMA::dbo TO spaflow_api;
-- The audit trail can be added to but not rewritten.
DENY UPDATE, DELETE ON dbo.AuditLogs TO spaflow_api;
