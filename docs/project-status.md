# Project Status — What Works Today

**Last updated:** 2026-10-15 · **Reflects:** `main` (up to PR #49) plus the unmerged branch `feature/issue-29-training-attendance-tracking`

This page answers one question: **what can the application actually do right now?** It separates three things that are easy to confuse:

- **API** — the backend can do it (testable in Swagger at http://localhost:5135/swagger).
- **Screen** — a user can do it in the website.
- **Placeholder** — the website shows something, but it is hard-coded sample content, not real data.

> **Rule for keeping this page useful:** every pull request that changes what the app can do must update this page in the same PR.

---

## 1. At a glance

| Area | API | Screen | GitHub issue | Code state |
|---|---|---|---|---|
| Login and registration | ✅ | ✅ Login, Register, Logout | #10 (closed) | Merged |
| Academies — create, edit, deactivate | ✅ Admin only | ❌ No screen | #12 | Merged (PR #49) |
| Teams — create, edit, deactivate | ✅ Admin only | ❌ No screen | #12 | Merged (PR #49) |
| Coaches — create, edit, assign to team | ✅ Admin only | ❌ No screen | #38 | Merged (PR #39) |
| Players — create, edit, move team, deactivate | ✅ | ❌ No forms; player list is **placeholder** | #14 | Merged (PR #48) |
| Player profile and development history | ✅ | ✅ View only (`/players/{id}`) | #25, #33 | Merged |
| Training sessions — create, edit | ✅ | ✅ Training page | #29 (#17 duplicate) | **Branch, not merged** |
| Attendance — record, correct | ✅ | ✅ Training page | #29 | **Branch, not merged** |
| Attendance statistics | ✅ Player and team % | ⚠️ Only per-session rate on Training page | #31 | Merged |
| Matches — create, edit, delete | ✅ | ✅ Matches page | #20 | Merged |
| Player match statistics and season totals | ✅ | ❌ No entry screen | #40 | Merged |
| Assessments and development goals | ✅ | ⚠️ Shown on profile; no entry forms | #42, #44 | Merged |
| Development reports | ✅ | ❌ No screen | #22, #35 | Merged |
| Dashboard | ✅ Overview counts | ⚠️ Mix of real and placeholder | #24 | Merged |

**Summary:** the backend covers almost all of the V1 requirements. Most of the remaining work is **screens**, plus a few security gaps (section 4).

---

## 2. Page by page — what is real

| Page | Real data | Placeholder or missing |
|---|---|---|
| **Login / Register** (`/login`, `/register`) | Fully working | — |
| **Dashboard** (`/`) | Player, team, academy counts; first four player names | Every player's attendance shows a fixed **94%**; age falls back to 15 when unknown; "position" shows preferred foot; the **training plan** and **development goals** panels are hard-coded examples |
| **Players** (`/players`) | — | **Entire list is hard-coded sample players.** It does not call the API |
| **Player profile** (`/players/{id}`) | Assessments, goals, attendance, recent matches | Position always shows "Position not recorded" (no position field exists yet); join date is the date the record was created |
| **Training** (`/training`) | Sessions, attendance rates, create/edit sessions, take attendance | Coach name cannot be chosen when an admin creates a session |
| **Matches** (`/matches`) | Fixtures, results, create/edit/delete | No screen to record per-player match statistics |
| **Academy** (menu item) | — | Points to the dashboard; there is no academy page |

---

## 3. How to check progress yourself (about 5 minutes)

1. **Start the app** — see [getting-started.md](getting-started.md), section 1.
2. **Click through the website** as both roles — see [getting-started.md](getting-started.md), sections 2–3. Compare what you see with section 2 of this page.
3. **See every backend capability** — open http://localhost:5135/swagger. Each endpoint listed there works today, even if it has no screen.
4. **Run the automated tests:**
   ```bash
   cd backend
   dotnet test
   ```
   Expected today: **86 passing on `main`**, **117 passing on the #29 branch**. Any failure means something is broken.
5. **See what changed recently:**
   ```bash
   git log --oneline -10
   ```
   Each merged feature appears as "Merge pull request #NN …".

---

## 4. Known gaps and risks

### Security — fix before anyone outside the team uses the system

| Gap | Impact |
|---|---|
| Anyone can register as **Administrator** on the Register page | Full admin access for anyone who can reach the site |
| Player list, match list, team list, and attendance statistics are visible to **every logged-in user across all academies** | Coaches can see other academies' players (youth personal data) |
| No lockout after repeated failed logins | Passwords can be guessed without limit |
| Login token is stored in a browser cookie readable by scripts | Higher risk if the site ever has a script-injection bug |

### Functional

| Gap | Notes |
|---|---|
| No screens for academies, teams, coaches, adding players, assessments, goals, match statistics, reports | All work through Swagger today |
| Players page shows placeholder data | Separate piece of work — needs its own branch |
| Database uses `EnsureCreated` instead of migrations | Adding new tables later will not update an existing database automatically |
| Tests write into the development SQLite database | Test data accumulates in your local database |
| No reactivation for deactivated academies, teams, or players | Deactivation is one-way for now |

### Bug found and fixed on the #29 branch

Recording a player's **first** attendance for a session crashed (HTTP 500) on `main`. This is fixed on `feature/issue-29-training-attendance-tracking`, with regression tests that reproduce the original failure.

---

## 5. GitHub housekeeping

These items make the GitHub issue list look less finished than the code actually is:

| Item | Action |
|---|---|
| #12, #14, #20, #22, #24, #25, #31, #33, #35, #38, #40, #42, #44 | Work is merged but issues are still open — review and close them, linking each to its PR |
| #17 | Duplicate of #29 — close as duplicate once #29 is merged |
| #22 / #35, #25 / #33 | Duplicate pairs — close one of each |
| PR #16 (open) | Reverts old player-management code — **close without merging**; merging would break player management |
| All open issues have **empty descriptions** | Add a short "Done when…" list to each new issue so progress can be judged against it |
| Future PRs | Write `Closes #NN` in the PR description so GitHub closes the issue automatically on merge |

---

## 6. Suggested next steps

1. Review and merge the #29 branch.
2. Close the open issues listed in section 5.
3. Fix the Administrator self-registration gap (own issue and branch).
4. Replace the placeholder Players page with real data (own issue and branch).
5. Add the missing management screens, starting with whichever the academy staff need first.
