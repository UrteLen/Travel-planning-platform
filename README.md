# Travel-planning-platform
---
## Project Vision & Scope

This platform will be designed to help group of planners plan, budget and settle expenses for a shared trip. From choosing activities and creating a schedule to automatically figuring out who owes whom at the end. The main objective is to replace mix of chats, spreadsheets and separate expense splitting apps that groups currently use.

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
9. **Checklists and location review journal:** Preparation and packing lists; after a visit, comments, ratings and photos detailing what you liked or didn’t like about a specific location.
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
3. Install the EF Core tool: `dotnet tool install --global dotnet-ef`
4. Save the connection string as a user secret (use the same password as in `.env`):
   `dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=travelplanner;Username=travel;Password=YOUR_PASSWORD" --project TravelPlanner`
5. Create the tables: `dotnet ef database update --project TravelPlanner`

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

Complete the local HTTPS, PostgreSQL, and JWT setup above. Run the following commands from the repository root. The test creates a new user, trip, and scheduled activity on each run. Use the separate `travelplanner_integration` database for test data.

Start PostgreSQL and create the test database once:

```bash
docker compose up -d db
docker compose exec db createdb -U travel travelplanner_integration
```

Start the test API with `GoogleRoutes__ApiKey=""` so scheduling tests run without calling Google.

Apply the migrations and start the API on port `7257`. The example uses zsh. Enter the `POSTGRES_PASSWORD` value from `.env` when prompted.

```zsh
(
  read -rs 'db_password?PostgreSQL password: '
  printf '\n'
  export ASPNETCORE_ENVIRONMENT=Development
  export GoogleRoutes__ApiKey=""
  export ConnectionStrings__Default="Host=localhost;Port=5432;Database=travelplanner_integration;Username=travel;Password=$db_password"
  dotnet ef database update --project TravelPlanner &&
    dotnet run --project TravelPlanner/TravelPlanner.csproj --no-launch-profile \
      --urls https://localhost:7257
)
```

Once the API is listening, leave it running and run the test in a second terminal:

```bash
dotnet test --project TravelPlanner.IntegrationTests/TravelPlanner.IntegrationTests.csproj
```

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

The Recommendations tab uses Google Places API (New). Without a key the rest of the app works, and recommendations return "not configured".

Ask a teammate for the team key, or create your own in Google Cloud (enable Places API (New) and create an API key). Save it as a user secret, and never commit it:

```sh
dotnet user-secrets set "GooglePlaces:ApiKey" "YOUR_KEY" --project TravelPlanner
```

Restart the API afterwards. On a deployed backend use the environment variable `GooglePlaces__ApiKey`.

### Google Routes API key

Activity scheduling uses Google Routes API to check travel time between activities.
Without a key, requests that need a route between different locations return HTTP 503.

Enable Routes API in Google Cloud and save the key as a user secret, and never commit it:

```sh
dotnet user-secrets set "GoogleRoutes:ApiKey" "YOUR_KEY" --project TravelPlanner
```

Restart the API afterwards. On a deployed backend use the environment variable `GoogleRoutes__ApiKey`.

The travel mode saved on a calendar entry describes how you get to that activity.
