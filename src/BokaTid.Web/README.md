# BokaTid.Web

React-appen (Vite + React Router) för BokaTid.

## Starta

1. Starta API:t först (`src/BokaTid.Api`, profilen **https** → https://localhost:7180).
2. I den här mappen:

```bash
npm install
npm run dev
```

3. Öppna <http://localhost:5173> och logga in med ett testkonto, t.ex. `klara.kund@example.com` och lösenordet från User Secrets.

I utveckling skickar Vite alla anrop till `/api` vidare till API:t (se `vite.config.js`). Körs API:t på en annan adress:

```bash
# PowerShell
$env:VITE_API_PROXY="https://localhost:7180"; npm run dev
```

## Sidor

| Sida | Roll | Innehåll |
|---|---|---|
| `/login` | Alla | Inloggning. Testkonton visas bara i utvecklingsläge. |
| `/boka` | Kund | Välj behandling → dag → tid hos en person i personalen → bekräfta. |
| `/mina-bokningar` | Kund | Kommande bokningar med avbokning, samt tidigare och avbokade. |
| `/personal` | Personal, Admin, SuperAdmin | Alla bokningar per dag, filter på status och personal. Avboka och markera som genomförd. |

## Säkerhet

- Menyer och sidor döljs beroende på roll (`RequireRole`), men det är **bara för användarvänlighet**. All behörighet kontrolleras i API:t.
- Token sparas bara i minnet (`AuthContext`), inte i `localStorage`. Den försvinner när sidan laddas om – då loggar man in igen.
- Får API:t svaret 401 loggas användaren ut automatiskt.
- Tider kommer i UTC från API:t och visas i svensk tid (`src/lib/format.js`).

## Struktur

```
src/
  api/client.js          fetch-wrapper och alla API-anrop
  auth/AuthContext.jsx   inloggad användare och token
  components/            Layout, RequireRole, meddelanden
  lib/format.js          datum, pris, statusnamn, roller
  pages/                 LoginPage, BookPage, MyBookingsPage, StaffBookingsPage
  App.jsx                routes
```

## Kommandon

| Kommando | Gör |
|---|---|
| `npm run dev` | Startar utvecklingsserver på port 5173 |
| `npm run build` | Bygger till `dist/` |
| `npm run lint` | Kör oxlint |
