# Kerko

Kerko searches Albanian records by name, license plate or phone number. The Next.js 15 frontend calls an ASP.NET Core 10 API backed by SQLite.

**Data Sources:** Includes leaked datasets such as those from the [2021 data breach](https://www.tiranatimes.com/massive-data-breach-exposes-wage-and-personal-info-of-more-than-637000-residents/).
No data is included in this repository.

## Screenshots

<p align="center">
  <img src="docs/screenshots/1.png" width="200" alt="Homepage - search form" />
  <img src="docs/screenshots/2.png" width="200" alt="Search results with category tabs" />
  <img src="docs/screenshots/3.png" width="200" alt="Dark mode" />
</p>

## Local development

Use the .NET 10 SDK and Node.js 22.13 or later. Tests run without the search database.

For local searches, set `KERKO_DB` to the absolute path of a compatible SQLite database and `KERKO_ADMIN_TOKEN` to a private development token. Start the API from the repository root.

```sh
cd backend/Kerko
ASPNETCORE_ENVIRONMENT=Development \
  KERKO_ADMIN_TOKEN="${KERKO_ADMIN_TOKEN:?Set a local admin token}" \
  ConnectionStrings__DefaultConnection="Data Source=${KERKO_DB:?Set the database path};Mode=ReadOnly" \
  ConnectionStrings__AnalyticsConnection="Data Source=analytics.local.db" \
  dotnet run --no-launch-profile --urls http://localhost:5000
```

Check [API health](http://localhost:5000/api/health). The API creates a separate local analytics database on startup.

In a second terminal, start the frontend from the repository root and open [localhost:3000](http://localhost:3000).

```sh
cd frontend
npm ci
NEXT_PUBLIC_API_URL=http://localhost:5000 npm run dev
```

## Checks

From the repository root, after installing frontend dependencies, run the following.

```sh
(cd backend && dotnet test)
(cd frontend && npm test && npm run lint && npm run build)
```

## Deployment

Vercel deploys the frontend from `main`. Its `NEXT_PUBLIC_API_URL` points to the ngrok tunnel. Both ngrok and the local Docker container must stay online for search and admin requests.

Deploy the backend separately with `backend/docker-compose.yml`. Set `KERKO_ADMIN_TOKEN` in `backend/.env`. The container mounts `backend/data/` and opens `kerko.db` read-only. Request logs in `analytics.db` are kept indefinitely by default.
