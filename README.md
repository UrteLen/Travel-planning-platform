# Travel-planning-platform
---
## Project Vision & Scope

This platform will be designed to help group of planners plan, budget and settle expenses for a shared trip. From choosing activities and creating a schedule to automatically figuring out who owes whom at the end. The main objective is to replace mix of chats, spreadsheets and separate expense splitting apps that groups currently use.

---

## Video Demo

<a href="https://youtu.be/2BhRpfqNd0g"><img src="https://i.ytimg.com/vi/2BhRpfqNd0g/maxresdefault.jpg" alt="Travel Planner – Planning a Weekend in Rome" width="720"></a>

[Watch the full demo on YouTube (4:57)](https://youtu.be/2BhRpfqNd0g)

---

## 10 Core Features

1. **Inviting participants and managing permissions:** Joining the trip via a code/link, roles (organiser, participant, possibly ‘view-only’), permission restrictions (who can amend the budget, activities, etc.).
2. **Budget planning and forecasting:** Category budgets (transport, accommodation, food, activities), comparison of planned and actual expenditure, cost per person, alerts when limits are exceeded, calculation of the minimum budget for the entire trip.
3. **Sharing of joint expenses and optimisation of debt settlement:** Calculation of who has paid what and balancing accounts.
4. **Voting and prioritising activities:** A list of suggested activities, voting, and automatic suggestions on what to include in the plan based on votes, budget and free time.
5. **Activity schedule with conflict checking:** When adding an activity, the system checks the duration, working hours and travel time between locations, if any. If there are overlaps with other activities, the system alerts the user if it is physically impossible to complete them all.
6. **Recommendation system based on the selected destination:** Users will be able to select the city they are visiting, and the system will provide recommended places by category (food, accommodation, activities). Recommendations can be filtered by rating.
7. **Automatic daily itinerary optimisation:** An optimal order of visits is generated from the selected places, taking into account distances, opening hours, duration of visits, and the start and end of the day.
8. **Calendar and overall trip overview:** A visual overview of days and activities.
9. **Packing list:** Each trip member has a personal preparation and packing list, grouped by category, with items that can be marked as packed or removed and a progress bar showing how much is ready.
10. **Plan version history, automatic re-planning and summary:** Who changed the plan and when, comparison and restoration of versions without affecting other changes, when an activity is cancelled, the system suggests an alternative and a comprehensive trip summary (expenses, timetables, payments) with the option to export to PDF.

---

## Local development with HTTPS

Requires .NET 10, Node.js with npm, and Docker Desktop.

Trust the local HTTPS certificate once on each developer's computer:

```sh
dotnet dev-certs https --trust
```

### Database (PostgreSQL in Docker)

Requires Docker Desktop. Run these once, from the repository root:

1. Copy `.env.example` to `.env` and choose a local password.
2. Start the database: `docker compose up -d`
3. Save the connection string as a user secret (use the same password as in `.env`):
   `dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=travelplanner;Username=travel;Password=YOUR_PASSWORD" --project TravelPlanner`

The tables are created and updated automatically when the API starts, so you do not need to run any migration command, also after pulling new migrations.

Stop the database with `docker compose down` (your data is kept).

The tables are created and updated automatically when the API starts, so you do not need to run any migration command, also after pulling new migrations.
Stop the database with `docker compose down` (your data is kept).

After pulling changes that include new migrations, run step 5 again.
Stop the database with `docker compose down` (your data is kept).

### JWT signing key

The API will not start without a signing key for login tokens (min. 32 characters).
It is a secret and must never be committed. Run once on each computer:

```sh
dotnet user-secrets set "Jwt:Key" "$(openssl rand -base64 48)" --project TravelPlanner
```

Each developer uses their own key; tokens made with one key are not valid on another computer.

### PostgreSQL integration tests

With Docker running and the .NET 10 SDK installed, run the full suite from the repository root:

```sh
dotnet test --project TravelPlanner.IntegrationTests/TravelPlanner.IntegrationTests.csproj
```

`ApiFactory` hosts the API in memory and uses Testcontainers to start a temporary PostgreSQL 17 container. It applies EF Core migrations, supplies a test JWT key and disables Google Routes so the tests never call the live routing service. The container is removed after the suite finishes.

You do not need to start the API or Docker Compose, create a test database, or configure local secrets.

### Health checks and metrics

The API exposes three operational endpoints (no sign-in needed):

| Endpoint | Meaning |
|---|---|
| `/health/live` | The process is running. Always `200 Healthy`; it does not check dependencies. |
| `/health/ready` | The API can serve requests. Checks the PostgreSQL connection and returns `200 Healthy` or `503 Unhealthy`. |
| `/metrics` | Prometheus text format: ASP.NET Core and runtime metrics plus the custom counter `travelplanner_expenses_added_total` (tagged by `category`). |

To see the metrics in Prometheus and Grafana locally, start the optional monitoring profile and the API:

```sh
docker compose --profile monitoring up -d
dotnet run --project TravelPlanner --launch-profile https
```

Prometheus is at http://localhost:9090 (check **Status > Targets**) and Grafana at http://localhost:3000 (`admin` / `admin`) with Prometheus already configured as a data source. Without `--profile monitoring`, `docker compose up` starts only PostgreSQL.
### Deployment

On a deployed backend, supply the key as an environment variable. The double underscore
maps to the `Jwt:Key` configuration setting:

```sh
Jwt__Key=<at least 32 random characters>
```

Set it in the hosting platform's secret store before rollout, and do the same for the
connection string (`ConnectionStrings__Default`). The app refuses to start if the key is
missing or too short. Changing the key logs every user out.

Start the backend from the repository root:

```sh
dotnet run --project TravelPlanner/TravelPlanner.csproj --launch-profile https
```

In a separate terminal, start the frontend:

```sh
cd travelplanner-frontend
npm install
npm run dev
```

- Website: https://localhost:5173
- API and Postman base URL: https://localhost:7157

Vite prepares the local certificate files automatically. Certificates and private
keys stay outside the repository and must not be committed or shared.

### Google Places API key

City search, activity locations, route starting locations and recommendations use Google Places API (New). A key is required to select a location when adding an activity or generating a route.

Ask a teammate for the team key, or create your own in Google Cloud (enable Places API (New) and create an API key). Save it as a user secret, and never commit it:

```sh
dotnet user-secrets set "GooglePlaces:ApiKey" "YOUR_KEY" --project TravelPlanner
```

Restart the API afterwards. On a deployed backend use the environment variable `GooglePlaces__ApiKey`.

Selecting an activity location also requests regular weekly opening hours (Place Details Enterprise). Review the hours before saving. They are saved with the activity and do not automatically reflect holidays or later changes. If hours are unavailable, enter them manually or leave them unrestricted.

### Google Routes API key

Activity scheduling and the route generator use Google Routes API for travel times.
Trip members choose one travel mode for the whole generated route (walking, driving or public transport).
The generator checks places in order of straight-line distance from each stop and uses the estimated travel time to find the first visit that fits its opening hours.
The generator skips places whose visit duration cannot fit any continuous opening window, including windows that span midnight. Each remaining candidate at a different location requires a separate, sequential Routes request. If the nearest candidate always fits, 40 activities need at most 40 requests. Rechecking skipped candidates from later stops can raise this to 820 requests (N × (N + 1) / 2), increasing latency and potential API charges.
If travel time is unavailable, generation stops with HTTP 503 and the previous route is preserved.
Generating a route does not change the calendar. Choose **Apply to Calendar** in Route generator or Calendar to add the entire suggestion. Existing entries are kept, and visits already scheduled at the same time for the same activity are skipped. Activities added from a route are skipped even if you move them or generate another route. Manual entries at other times do not block the same activity unless there is a conflict. Removing it allows the visit to be applied again. A scheduling or travel conflict prevents the whole update. Regenerate routes saved before this feature to link them to their activities.

Home, Summary & PDF and the exported trip schedule use calendar entries, including manually scheduled activities.
Without a key, requests that need a route between different locations return HTTP 503.

Enable Routes API in Google Cloud and save the key as a user secret, and never commit it:

```sh
dotnet user-secrets set "GoogleRoutes:ApiKey" "YOUR_KEY" --project TravelPlanner
```

Restart the API afterwards. On a deployed backend use the environment variable `GoogleRoutes__ApiKey`.

The travel mode saved on a calendar entry describes how you get to that activity.
