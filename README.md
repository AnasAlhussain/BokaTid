# BokaTid

Bokningssystem med rollbaserad åtkomst för en påhittad salong.
Grupp: Anas Alhussain, Hanan Ahmad och Isak Regell.

| Del | Teknik |
|---|---|
| Backend | C# / ASP.NET Core Web API (.NET 10) |
| Inloggning | ASP.NET Core Identity + JWT |
| Databas | SQL Server + Entity Framework Core |
| Loggning | Serilog (konsol + fil i `logs/`) |
| API-dokumentation | OpenAPI + Swagger UI |
| Frontend | React (Vite) – läggs till i `src/BokaTid.Web` |
| Test / BDD | xUnit, integrationstester, Reqnroll – läggs till i `tests/` |

---

## Kom igång (backend)

### 1. Förutsättningar

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server: **LocalDB** (följer med Visual Studio på Windows) eller SQL Server i **Docker** (Mac/Linux)
- EF Core-verktyget: `dotnet tool install --global dotnet-ef`

### 2. Hemligheter (User Secrets – hamnar aldrig i Git)

Kör i mappen `src/BokaTid.Api`:

```bash
dotnet user-secrets set "Jwt:Key" "byt-till-en-lång-slumpmässig-nyckel-minst-32-tecken"
dotnet user-secrets set "Seed:DefaultPassword" "Test1234!"
```

`Seed:DefaultPassword` är lösenordet som alla påhittade testkonton får i den lokala testmiljön.

**Använder ni SQL Server i Docker** i stället för LocalDB:

```bash
docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=Dev_Passw0rd!" -p 1433:1433 --name bokatid-sql -d mcr.microsoft.com/mssql/server:2022-latest

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=BokaTidDb;User Id=sa;Password=Dev_Passw0rd!;TrustServerCertificate=True"
```

### 3. Skapa första migrationen

```bash
cd src/BokaTid.Api
dotnet ef migrations add InitialCreate -- --environment Development
```

> Om ni redan har startat API:t utan migration har databasen skapats med `EnsureCreated`.
> Ta då bort den först: `dotnet ef database drop -- --environment Development`

### 4. Starta

```bash
dotnet run --launch-profile https
```

- Swagger UI: <https://localhost:7180/swagger>
- Hälsokontroll: <https://localhost:7180/health>

Vid start i Development körs migrationerna automatiskt och påhittad testdata läggs in (roller, användare, tjänster, tider och bokningar).

### 5. Prova API:t

Öppna `src/BokaTid.Api/BokaTid.Api.http` i Visual Studio, Rider eller VS Code (REST Client). Filen loggar in som de olika rollerna och innehåller anrop som **ska nekas**.

---

## Påhittade testkonton

| Roll | Namn | E-post |
|---|---|---|
| SuperAdmin | Sam Systemsson | superadmin@example.com |
| Admin | Alva Adminsdotter | admin@example.com |
| Anställd | Erik Exempelsson | erik.anstalld@example.com |
| Anställd | Elin Testström | elin.anstalld@example.com |
| Kund | Klara Kundberg | klara.kund@example.com |
| Kund | Kalle Provsson | kalle.kund@example.com |

Lösenord: det ni satte i `Seed:DefaultPassword`.

Seed-data innehåller även 4 aktiva tjänster och 1 inaktiv tjänst, lediga tider för Erik och Elin på vardagar, samt bokningar:

- Klara: en bokning om ca 3 dagar (kan avbokas), en snart (inom 24 h – kan inte avbokas av kunden) och en tidigare genomförd.
- Kalle: en bokning om ca 2 dagar och en avbokad. **Klara ska aldrig kunna se eller avboka Kalles bokningar.**

---

## API och behörighet

| Metod och sökväg | Roller |
|---|---|
| `POST /api/auth/register` | Anonym (blir alltid Customer) |
| `POST /api/auth/login` | Anonym |
| `GET /api/auth/me` | Inloggad |
| `GET /api/services`, `GET /api/services/{id}` | Anonym |
| `POST/PUT/DELETE /api/services` | Admin, SuperAdmin |
| `GET /api/timeslots` | Inloggad (kunder ser bara lediga framtida tider) |
| `POST /api/timeslots`, `DELETE /api/timeslots/{id}` | Personal (anställd: bara egna) |
| `GET /api/bookings` | Inloggad (kund: egna, personal: alla) |
| `GET /api/bookings/{id}` | Ägaren eller personal – annars 404 |
| `POST /api/bookings` | Customer |
| `POST /api/bookings/{id}/cancel` | Ägaren (senast 24 h innan) eller personal |
| `POST /api/bookings/{id}/complete` | Personal |
| `GET/POST /api/admin/employees`, `GET /api/admin/customers` | Admin, SuperAdmin |
| `GET/POST /api/admin/admins` | SuperAdmin |
| `PUT /api/admin/users/{id}/role` | SuperAdmin |
| `PUT /api/admin/users/{id}/active` | Admin (anställda/kunder), SuperAdmin |
| `GET /api/admin/audit-logs` | SuperAdmin |
| `GET /health` | Anonym |

### Hur åtkomsten kontrolleras

1. **Vilken roll?** – `[Authorize(Roles = ...)]` på controllers/endpoints.
2. **Vem äger datan?** – i service-lagret (`BookingService.CanAccessAsync`). Bokningens `CustomerId` jämförs med `sub` i JWT-token. Ägaren sätts alltid från token, aldrig från request-body.
3. **Fortfarande giltig?** – vid varje anrop kontrolleras att kontot är aktivt och har samma roll som i token (`OnTokenValidated` i `Program.cs`).

Nekad åtkomst loggas som `Warning` och sparas i audit-loggen.

---

## Projektstruktur

```
BokaTid.slnx
src/BokaTid.Api/
  Auth/            JWT, inloggad användare, loggning av nekad åtkomst
  Controllers/     REST-endpoints (tunna – logiken ligger i Services)
  Data/            AppDbContext och DbSeeder (påhittad testdata)
  Domain/          Entiteter och roller
  Dtos/            Request/response-objekt
  Infrastructure/  Felhantering, säkerhetsheaders, databasinitiering
  Services/        Affärsregler och ägarkontroller
  Program.cs       Konfiguration och middleware
tests/             (kommer) enhetstester, integrationstester, BDD
```

## Konfiguration

| Nyckel | Beskrivning |
|---|---|
| `ConnectionStrings:DefaultConnection` | Anslutning till SQL Server |
| `Jwt:Key` | Hemlig nyckel (minst 32 tecken) – **User Secrets / miljövariabel** |
| `Jwt:ExpiresMinutes` | Tokens livslängd (standard 60) |
| `Cors:AllowedOrigins` | Frontendens adress (standard `http://localhost:5173`) |
| `Booking:CustomerCancellationLimitHours` | Avbokningsgräns för kunder (standard 24) |
| `Seed:Enabled` / `Seed:DefaultPassword` | Påhittad testdata |
| `Database:InitializeOnStartup` | Kör migrationer vid start (standard: bara i Development) |

Alla tider lagras och skickas i **UTC**.
