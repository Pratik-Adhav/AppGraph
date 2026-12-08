# SampleShopDb

Ground-truth database for AppGraph's Layer 3 (database analysis). Expected results: `../EXPECTED.md`
("Database (Layer 3a)").

| File | Purpose |
|------|---------|
| `SampleShopDb.sql` | Drops and recreates `SampleShopDb` (6 tables, 2 views, 2 functions, 8 procedures). |
| `create-reader.sql` | Creates the read-only login `appgraph_reader` (CONNECT, VIEW DEFINITION, SELECT on `sys.sql_expression_dependencies`; no data access). |
| `deploy.sh` | Runs both scripts in your SQL Server Docker container. |

## Deploy to a local SQL Server 2022 container

1. Start Docker Desktop, then start your container: `docker start <container-name>`.

   No container yet? Create one:
   ```sh
   docker run -d --name sql2022 -p 1433:1433 \
     -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e MSSQL_SA_PASSWORD='<strong sa password>' \
     mcr.microsoft.com/mssql/server:2022-latest
   ```
2. Set the two passwords. The reader password is the one AppGraph and its tests use; putting both in `~/.zshrc` keeps
   them out of shell history and the repo:
   ```sh
   export MSSQL_SA_PASSWORD='<sa password>'
   export APPGRAPH_SQL_PASSWORD='<password to give appgraph_reader>'
   ```
3. Deploy: `fixtures/SampleShop/db/deploy.sh`. Set `SQLSERVER_CONTAINER=<name>` if several SQL containers are running.

The script is re-runnable: it drops and recreates the database every time.

## How AppGraph connects

`Server=localhost,1433; Database=SampleShopDb; User Id=appgraph_reader; Password=$APPGRAPH_SQL_PASSWORD;
Encrypt=True; TrustServerCertificate=True; ApplicationIntent=ReadOnly`

When `APPGRAPH_SQL_PASSWORD` is not set, the Console skips the database layer and the database tests are reported
as **skipped** (not passed).
