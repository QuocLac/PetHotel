# PetHotel database setup and schema reference

Baseline: application commit `bb6226d9aad2fdf315e09e26c79f31d11722a131`. SQL Server 2022 or later.

## Schema reference for the report (Appendix A)

`PetHotel.Schema.sql` is a cleaned, schema-only SSMS export from 2026-11-30. It contains 89 tables (including the empty EF migration history table), one sequence, 228 separately created nonclustered indexes, 173 foreign keys, 202 check constraints and 46 default constraints. It contains no rows, login/user creation, seed data, credentials, machine-specific file paths or staging marker. It is not a backup of business data.

Create a fresh, dedicated database in SSMS (or sqlcmd):

```sql
CREATE DATABASE [PetHotel_SchemaDemo];
GO
```

Select that database in SSMS and execute `PetHotel.Schema.sql` in a fresh session; alternatively, for the Windows local default SQL instance:

```powershell
sqlcmd -S "lpc:(local)" -E -C -b -d PetHotel_SchemaDemo -f 65001 -i database/PetHotel.Schema.sql
```

The script rejects nonempty databases and database names outside the dedicated SchemaDemo naming convention. It uses a transaction, rolls back on error and should be executed once per empty database. Do not execute it on an existing application database.

Validation: applied successfully to a new isolated SQL database on 2026-11-30; object counts and zero table rows were verified; repeat execution was rejected (error 51002). The temporary validation database was removed.

## Runnable application database (separate from the reference)

The schema snapshot does not contain EF migration history rows or bootstrap/catalog data. Do not apply EF migrations on top of it. For a runnable application, provision a different empty database named PetHotel on the intended SQL Server instance and use the repository's EF Core migrations. From the repository root, for the Windows local SQL instance:

```powershell
dotnet tool restore
dotnet ef database update --project src/PetHotel.Infrastructure --startup-project src/PetHotel.Web --context AppDbContext --configuration Release --connection "Server=lpc:(local);Database=PetHotel;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5" -- --environment Development
```

Confirm the instance and database before running; do not overwrite existing data. Follow the root README for startup, required local configuration, runtime SQL permissions, and Docker deployment. Set any integration secrets locally; never commit them. Check `/health/live` and `/health/ready` after starting the application. Migration-based startup was not retested as part of the schema-export validation.
