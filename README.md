# Kerko

A search platform for Albanian public record databases.

**Stack:** .NET 10 (ASP.NET Core) + Next.js 15 (React 19) + SQLite
**Database:** 1.1GB+ of indexed, read-only records across 4 tables

**Data Sources:** Includes leaked datasets such as those from the [2021 data breach](https://www.tiranatimes.com/massive-data-breach-exposes-wage-and-personal-info-of-more-than-637000-residents/).
No data is included in this repository.

## Screenshots

<p align="center">
  <img src="docs/screenshots/1.png" width="200" alt="Homepage - search form" />
  <img src="docs/screenshots/2.png" width="200" alt="Search results with category tabs" />
  <img src="docs/screenshots/3.png" width="200" alt="Dark mode" />
  <img src="docs/screenshots/3.png" width="200" alt="Dark mode expanded" />
</p>

## Search types

| Endpoint | Description |
|----------|-------------|
| `/api/kerko` | Search by first + last name across all 4 tables (Person, Rrogat, Targat, Patronazhist) |
| `/api/targat` | Search by license plate number |
| `/api/telefon` | Search by phone number |
| `/api/health` | Health check with DB connectivity verification |

Albanian diacritics (c/e) are normalized so searching "kuci" finds "Kuci".

## Local development

### Prerequisites
- .NET 10 SDK
- Node.js 22+

### Backend
```bash
cd backend/Kerko
dotnet restore
dotnet run
```
Runs on `http://localhost:5000`. Requires a SQLite database at the path configured in `appsettings.json`.

### Frontend
```bash
cd frontend
npm install
npm run dev
```
Runs on `http://localhost:3000`. Set `NEXT_PUBLIC_API_URL` to point to the backend.

### Tests
```bash
cd backend
dotnet test
```

## Deployment

- **Frontend:** Vercel (auto-deploys from main) at `kerko.vercel.app`
- **Backend:** Local Docker, exposed through an ngrok tunnel configured as the
  Vercel `NEXT_PUBLIC_API_URL`
- **Availability:** Searches require the local Docker container and ngrok agent
  to remain online
- **CI:** GitHub Actions builds and tests changed frontend/backend code; it does
  not deploy the backend

### Analytics backups

Docker Compose sets `Analytics__BackupDirectory` to `/app/data/backups/daily`
(`backend/data/backups/daily` on the host). The backend snapshots the analytics
database on startup and once per UTC day. Each weekday has one slot. A new
snapshot replaces that slot only after SQLite verifies its integrity. A failed
backup is retried hourly. Omitting the directory disables scheduled backups.

The live request log keeps its independent retention setting. These local
snapshots contain search terms and IP addresses. Restrict access and keep
a protected off-device copy for recovery after disk failure. To inspect logs
outside Docker, open a copy of a completed snapshot. Avoid opening the live
SQLite files from the host while the container is writing to them.
