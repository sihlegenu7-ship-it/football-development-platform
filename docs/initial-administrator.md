# Setting Up the First Administrator

This guide is for anyone deploying the API to a **non-development environment** (Staging, Production or any other environment that is not `Development`).

Outside Development the API never creates a default administrator and never seeds sample data. You provide the first administrator and the JWT signing key yourself through protected configuration. If either is missing, **the API refuses to start** and tells you which settings to supply.

There is no public sign-up. Every account, including coaches, is created by an administrator.

The platform manages **one academy** (see [Setting up the academy](#setting-up-the-academy)). Opposing clubs in fixtures are typed in by name and never need accounts or records here.

---

## How the API decides at startup

| Environment | Database already has an administrator | `InitialAdministrator` settings | What happens |
|---|---|---|---|
| Development | — | — | Sample data and the development administrator are created in an empty database (see [getting-started.md](getting-started.md)). |
| Any other | Yes | Ignored | Starts normally. |
| Any other | No | Set | Creates that administrator, then starts. |
| Any other | No | Missing | **Stops** with an error naming the missing settings. Nothing is created. |
| Any other | No | Password breaks the password rules | **Stops** with the reason. Nothing is created. |

The environment comes from `ASPNETCORE_ENVIRONMENT`. If it is not set, ASP.NET Core uses `Production`, so a forgotten setting fails safe.

---

## Settings

| Setting | Environment variable | Value |
|---|---|---|
| `InitialAdministrator:Email` | `InitialAdministrator__Email` | The first administrator's email (their username). |
| `InitialAdministrator:Password` | `InitialAdministrator__Password` | A strong password: at least 8 characters, with uppercase, lowercase, a digit and a symbol. Use a password manager to generate it. |

Supply both from your platform's secret store (for example a key vault, a Kubernetes secret or protected pipeline variables) as environment variables. **Never** put them in `appsettings*.json`, source control, tickets or chat.

The API does not log the password.

---

## Steps for a new deployment

1. **Generate the credentials.** Choose the administrator's email and generate a strong password in your password manager.
2. **Add them as deployment secrets** for the API: `InitialAdministrator__Email` and `InitialAdministrator__Password`.
3. **Add a JWT signing key** as the deployment secret `JwtSettings__SecretKey` (see [JWT signing key](#jwt-signing-key) below). Without one the API will not start.
4. **Deploy and start the API.** On first start it creates the administrator. If it stops instead, read the error: the settings are missing or the password breaks the rules.
5. **Sign in** with the configured email and password and confirm you reach the dashboard.
6. **Remove the `InitialAdministrator` secrets** from the deployment and restart. They are only read when no administrator exists, so they are no longer needed. Keep the credentials in your password manager. There is no password-change feature yet, so this password stays in use.
7. **Set up the academy** (see below).
8. **Create the other accounts** (see below).

---

## Setting up the academy

The platform manages a single academy: ours. Teams, coaches, players, training, attendance, development records and fixtures all belong to it, and every account, administrators included, works only within it.

**First-time setup.** Signed in as the first administrator, create the academy once:

```json
POST /api/academies
{ "name": "<academy name>", "location": "<town>", "contactEmail": "<office email>", "contactPhone": "<phone>" }
```

After that:

- Creating a second academy is refused (409).
- `GET /api/academy` returns the academy, and the website shows its name on the dashboard.
- Teams, coaches and players are created in the academy automatically, so leave `academyId` out of those requests. A request that names any other academy is refused (400), and coaches cannot be moved to another academy.
- Update the academy's details with `PUT /api/academies/{id}`.

Until the academy is set up, administrators see empty lists and cannot create teams, coaches or players.

**Databases with several academy records.** A database created before single-academy mode may contain more than one academy record. The API then cannot tell which one is ours, so it serves no academy data and `GET /api/academy` explains the problem. Choose the right record and supply its ID:

| Setting | Environment variable | Value |
|---|---|---|
| `Academy:Id` | `Academy__Id` | The ID of this platform's academy record. Leave it empty when the database holds a single academy. |

The other academy records stay in the database untouched, but nobody can read or change them through the API. A malformed `Academy:Id` stops the API at startup.

**Database upgrade.** Fixtures now record whether a match is home or away. The API adds the new `IsHome` column to an existing database automatically when it starts, so there is no migration command to run. Existing fixtures keep working and show home/away as not set until someone edits them.

---

## JWT signing key

The API signs every login token with `JwtSettings:SecretKey` and checks every request's token against the same key. **Anyone who knows the key can create their own tokens, including Administrator tokens.**

| Environment | What the API accepts |
|---|---|
| Development | The development key committed in `appsettings.Development.json`. Convenient locally, and never accepted anywhere else. |
| Any other | Only a key you supply. The API **refuses to start** if the key is missing, is a value committed to the repository or contains placeholder words such as "replace" or "development", is shorter than 44 characters, or is too repetitive to be random. The error names the setting but never shows the key. |

`appsettings.json` deliberately has an empty key, so a deployment that forgets to supply one stops instead of running with a key everyone can read.

Generate a key of 48 random bytes. Either command prints a 64-character value:

```bash
openssl rand -base64 48
```

```powershell
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
```

Store it in your secret store and supply it as the environment variable `JwtSettings__SecretKey`. Never put it in `appsettings*.json`, source control, tickets or chat.

**Changing the key** signs everyone out, because existing tokens stop validating. Change it straight away if it may have been exposed, and if a deployment ever ran with the old placeholder key.

---

## Creating more accounts

Only a signed-in administrator can create accounts, through `POST /api/auth/users`. Until there is a screen for this, use Swagger (available in Development) or any HTTP client with the administrator's token.

### Another administrator

```json
POST /api/auth/users
{ "email": "<email>", "password": "<strong password>", "role": "Administrator" }
```

### A coach

A coach login must belong to exactly one coach record.

1. Create the coach record: `POST /api/coaches` with first name, last name and email. The coach joins our academy automatically.
2. Assign their team: `POST /api/coaches/{coachId}/team`.
3. Create the login with the **same email**:

   ```json
   POST /api/auth/users
   { "email": "<coach email>", "password": "<strong password>", "role": "Coach" }
   ```

4. Give the coach their password through a secure channel.

The API refuses a coach login when no coach record has that email (400), or when more than one coach record does (409). Emails are compared without regard to upper or lower case. Two coach records cannot share an email.

---

## Upgrading an existing non-development deployment

Earlier versions created `admin@grassroots.local` with the password `Admin123!` in **every** environment when the database was empty. If your deployment's database was created by an earlier version:

1. Check whether a user with the email `admin@grassroots.local` exists.
2. If it does, create your own administrator first (`POST /api/auth/users`), sign in as that administrator, and then remove the `admin@grassroots.local` account with your database tools. There is no API for removing accounts yet.
3. Treat any data that account could reach as potentially exposed, and follow your organisation's incident process.
