-- Least-privileged login for AppGraph: may read catalog metadata, module definitions and dependencies, nothing else.
-- No db_datareader (no table data), no EXECUTE, no write permissions.
-- sqlcmd variable: $(ReaderPassword)
USE master;
GO

IF SUSER_ID(N'appgraph_reader') IS NULL
    CREATE LOGIN appgraph_reader WITH PASSWORD = N'$(ReaderPassword)', CHECK_POLICY = OFF, DEFAULT_DATABASE = SampleShopDb;
ELSE
    ALTER LOGIN appgraph_reader WITH PASSWORD = N'$(ReaderPassword)';
GO

USE SampleShopDb;
GO

IF USER_ID(N'appgraph_reader') IS NULL
    CREATE USER appgraph_reader FOR LOGIN appgraph_reader;
GO

GRANT VIEW DEFINITION TO appgraph_reader;
GO

-- sys.sql_expression_dependencies additionally requires SELECT on the view itself (by default only db_owner has it).
-- Metadata only: this does not grant access to any table data.
GRANT SELECT ON sys.sql_expression_dependencies TO appgraph_reader;
GO
