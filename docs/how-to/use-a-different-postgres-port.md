# Use a different Postgres port

Do this when another Postgres already uses port 5432 on your machine. The examples use 5433.

1. Set the port in `deploy/.env` (copy `deploy/.env.example` first if the file doesn't exist):

   ```bash
   POSTGRES_PORT=5433
   ```

2. Recreate the container:

   ```bash
   docker compose -f deploy/compose.dev.yaml up -d
   ```

3. Start the server with a connection string for that port:

   ```bash
   cd server
   ConnectionStrings__Hollow="Host=localhost;Port=5433;Database=hollow;Username=hollow;Password=hollow" \
     dotnet run --project src/Hollow.Server
   ```

   If you changed `POSTGRES_PASSWORD`, use it here too.

4. Check that the server reaches the database:

   ```bash
   curl -i http://localhost:5080/health/ready
   ```

   It answers 200.

Keep the port out of `appsettings*.json` and `launchSettings.json`: both are committed and shared. The server container (`--profile server`) reaches Postgres inside Docker and isn't affected by `POSTGRES_PORT`.
