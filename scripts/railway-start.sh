#!/bin/sh
# Railway start command for the API service.
# 1. Creates the fictitious demo only if the database is empty (never wipes an existing one).
# 2. Starts the API from its publish folder so it finds its appsettings.json.
set -e
dotnet out/seed/Arraigo.Seed.dll --if-empty
cd out/api
exec dotnet Arraigo.Api.dll
