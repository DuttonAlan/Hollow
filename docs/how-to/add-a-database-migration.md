# Add a database migration

Do this after changing an entity or its mapping. You don't need a running database to create a migration.

1. Change the entity in `server/src/Hollow.Server/Infrastructure/Data/Entities/` and its mapping in `Infrastructure/Data/Configurations/`. Each entity has its own `IEntityTypeConfiguration<T>` class there, which the context picks up automatically.

2. Create the migration from `server/`:

   ```bash
   dotnet tool restore
   dotnet ef migrations add <Name> --project src/Hollow.Server --output-dir Infrastructure/Data/Migrations
   ```

3. Read the generated file in `Infrastructure/Data/Migrations/`. Look closely at dropped columns and tables: EF Core can generate a rename as a drop and an add, which loses the data.

4. Apply it by starting the server. In Development it applies pending migrations at startup.

   ```bash
   dotnet run --project src/Hollow.Server
   ```

5. Run the tests, which apply the migrations to a fresh Postgres (Docker must be running):

   ```bash
   dotnet test
   ```

Commit the migration together with the model change. CI fails if the model has changes without a migration. To check that yourself:

```bash
dotnet ef migrations has-pending-model-changes --project src/Hollow.Server
```

`dotnet ef database update` uses a fixed connection string (`localhost`, default port) and doesn't read the server's configuration, so apply migrations by starting the server instead.
