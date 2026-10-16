# Getting Started — Running and Logging In

This guide explains how to start the Grassroots Football Development Platform on your machine, how to log in as an Administrator or a Coach, and the rules the system applies to accounts and sessions.

The platform manages **one academy**. Every team, coach, player, training session and fixture belongs to it, and opposing clubs in fixtures are simply typed in by name (section 7).

> **Local development only.** The accounts and passwords in this guide exist only in your local development database. The API creates them only when `ASPNETCORE_ENVIRONMENT` is `Development`. For any other environment, follow [initial-administrator.md](initial-administrator.md).

---

## 1. Start the application

You need two terminals: one for the API and one for the website.

### Terminal 1 — API (backend)

```bash
cd backend/GrassrootsFootball.API
dotnet run
```

- The API runs at **http://localhost:5135**.
- API documentation (Swagger) is at **http://localhost:5135/swagger** — useful for actions that have no screen yet.
- On first start, the API creates the development database with a sample academy, team, players and fixture, and a starter administrator account (see section 2).

### Terminal 2 — Website (frontend)

```bash
cd frontend
npm install        # first time only
npm run dev
```

- The website runs at **http://localhost:3000**.
- It talks to the API at `http://localhost:5135` by default. To point it somewhere else, set `NUXT_PUBLIC_API_BASE_URL` before starting.

> **After pulling or switching branches,** stop and restart the API (`Ctrl+C`, then `dotnet run`) so it runs the latest code. The website reloads itself, but refresh the browser page.

---

## 2. Log in as Administrator

In the **Development** environment only, a starter administrator account is created automatically the first time the API runs against an empty database. It is never created in any other environment.

| Field | Value |
|---|---|
| Email | `admin@grassroots.local` |
| Password | `Admin123!` |

1. Open **http://localhost:3000/login**.
2. Enter the email and password above.
3. You are taken to the dashboard. Your role appears in the top bar.

---

## 3. Log in as Coach

There is no ready-made coach login, and there is **no public sign-up**: only an administrator can create accounts. A coach needs **two things with the same email address**, both created by an administrator:

1. **A coach record**. It links the coach to the academy and the teams they coach.
2. **A login account**, created with `POST /api/auth/users`.

There are no screens for this yet, so use Swagger. First log in as administrator: call `POST /api/auth/login` with the admin email and password, copy the `token` from the response, click **Authorize**, and paste `Bearer <token>`.

The development database already contains a coach record for **`coach@grassroots.local`**, who coaches the **U17 Development Squad**. To give it a login, call `POST /api/auth/users` with:

```json
{ "email": "coach@grassroots.local", "password": "Coach123!", "role": "Coach" }
```

Then log in on **http://localhost:3000/login** with that email and password.

### Adding another coach

1. Create the coach record: `POST /api/coaches` with first name, last name and email. The coach joins the academy automatically.
2. Assign a team: `POST /api/coaches/{coachId}/team` with the team ID (from `GET /api/teams`).
3. Create the login: `POST /api/auth/users` with **the same email**, a password, and `"role": "Coach"`.

The API refuses a coach login if no coach record has that email, or if more than one does. Emails are compared without regard to upper or lower case.

---

## 4. Login rules

### Passwords

A password must have **all** of the following:

- at least **8 characters**
- at least one **uppercase** letter (A–Z)
- at least one **lowercase** letter (a–z)
- at least one **digit** (0–9)
- at least one **symbol** (for example `! @ # $ %`)

`Coach123!` is valid. `Coach1234` is rejected (no symbol).

### Email addresses

- Each email can have **only one** login. Creating a second login for the same email returns "A user with this email already exists."
- Email is the username — you always log in with your email.

### Sessions

- A login lasts **60 minutes**. After that, pages stop loading data or show "Your session has expired".
- **Fix:** click **Logout** in the top bar and log in again.
- Logging out removes the login from this browser only.

### Failed logins

- A wrong email or wrong password shows the same message ("Unable to sign in…"). The system does not reveal which one was wrong.
- There is currently **no lockout** after repeated failed attempts.

### Pages that need a login

- Only **Login** and **Register** are open to everyone. Register only explains that an administrator creates accounts.
- Every other page redirects to Login and returns you to the page you wanted after you sign in.
- If you are already logged in, visiting Login or Register takes you to the dashboard.

---

## 5. What each role can do

| Action | Administrator | Coach |
|---|---|---|
| View training sessions and attendance | ✅ | ✅ |
| View dashboard, player list, matches, teams | ✅ | ✅ |
| Create, edit, delete fixtures (any of our teams) | ✅ | ✅ |
| Create logins (administrators and coaches) | ✅ | ❌ |
| Set up and edit the academy; create, edit, deactivate teams | ✅ | ❌ |
| Create and manage coach records | ✅ | ❌ |
| Create, edit, move, deactivate players | ✅ Any player | ✅ Only players in teams they coach |
| Create and edit training sessions | ✅ Any team | ✅ Only teams they coach |
| Record and correct attendance | ✅ Any team | ✅ Only teams they coach |
| Record assessments and development goals | Needs a coach record | ✅ Players in own academy |

Everything above is limited to this platform's academy. A coach has access only when their coach record belongs to it.

Permissions are enforced by the API, not just hidden in the website. If a coach tries something outside their teams, the API refuses and the page shows the reason.

---

## 6. Troubleshooting

| Problem | Likely cause | What to do |
|---|---|---|
| "Unable to load … data" on every page | API not running, or session expired | Check Terminal 1 is running; log out and in again |
| Login fails with the correct password | No login exists in **this** database | Ask an administrator to create it (section 3) |
| Coach sees "You do not have permission" | No coach record with that email, or not their team | Check the coach record's email and team (section 3) |
| Old behaviour after switching branches | API still running old code | Restart the API |
| Creating a login says the password is invalid | Missing a symbol, digit, or upper/lowercase letter | See the password rules in section 4 |
| Creating a coach login returns 400 or 409 | No coach record with that email, or more than one | Create or fix the coach record first (section 3) |
| API stops at startup with "No administrator account exists" | Not running as `Development` and no first administrator configured | Follow [initial-administrator.md](initial-administrator.md) |
| Dashboard shows "Academy: Not set up" and every list is empty | The academy has not been created yet, or the database holds several academy records | See "Setting up the academy" in [initial-administrator.md](initial-administrator.md) |

---

## 7. Fixtures against other clubs

Opposing clubs do **not** join the platform. They need no account, academy or team record: you type the club's name when you create the fixture.

1. Open **Matches** and click **Add match**.
2. **Our team:** choose one of the academy's teams.
3. **Opposing club:** type the club's name, for example `Riverside United`.
4. Set **Home or away**, the **match date** and **kick-off time**, the **competition** and, if known, the **venue**.
5. Save. Edit the fixture later to correct details or record the **result**.

Player match statistics are recorded against our team's players for that fixture, and season totals are calculated from them. Fixtures created before home/away was added show "—" in the H/A column until they are edited.

---

## 8. Running the tests

```bash
cd backend
dotnet test
```

The tests use their own SQLite file (`grassrootsfootball.tests.db` in the test output folder), recreated on every run. They never touch your development database. To check the website builds:

```bash
cd frontend
npm run build
```
