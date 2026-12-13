# Skills system: developer guide

*For frontend and backend devs who **use** the skills system: search skills, show matches, curate skills. Why it's built this way: [skills-model-design.md](skills-model-design.md).*

Every example in this guide was run against the real code (2026-12-13): the requests and responses are copied from a local run, the Angular code was built with `ng build`, and the C# examples were compiled and run in a test.

## Contents
1. [Overview](#1-overview)
2. [Frontend: the endpoints](#2-frontend-the-endpoints)
3. [Backend: using the services](#3-backend-using-the-services)
4. [Local setup](#4-local-setup)
5. [Changing the algorithm](#5-changing-the-algorithm)
6. [Rules and pitfalls](#6-rules-and-pitfalls)
7. [FAQ](#7-faq)

## 1. Overview

```text
 Angular (ehb-connect.client)
   │  HTTP + session cookie, e.g. GET /api/projects/1/candidates
   ▼
 Controllers (ehb-connect.Server/Controllers)
   │  SkillsController · ProjectMatchingController · AdminSkillsController
   │  login and role checks happen HERE
   ▼
 ProjectMatchingService (ehb-connect.Server/Skills)            ┌──────────────┐
   │  loads project skills + student skills with EF  ─────────▶│  SQL Server  │
   │  gets the cached skill graph (ISkillGraphProvider) ──────▶│  (EF Core)   │
   │  applies the privacy rules (who may be matched)           └──────────────┘
   ▼
 IMatchingService (ehb-connect.Matching, HierarchyMatchingService)
      pure C#: graph + skills in → score + explanation out. NO database.
```

Three layers, each with one job:

| Layer | Knows about | Doesn't know about |
|---|---|---|
| **Frontend** | URLs, DTO shapes, status codes | the graph, the database |
| **`ProjectMatchingService`** (+ `SkillSearchService`, `SkillCurationService`) | EF, users, projects, privacy rules | HTTP, who is logged in (the controller passes the user id) |
| **`IMatchingService`** | the skill graph and the matching formulas | the database, users, HTTP |

**The rule: the matcher never touches the database.** Server loads the whole skill graph once, caches it in memory (`SkillGraphCache`) and passes it in. That's what makes the matcher fast and testable without a database.

Two words you'll see everywhere:
- **Enabled** (`Skill.IsEnabled`): an admin decided users may pick this skill. Imported skills start disabled.
- **Active** (`Skill.IsActive`): the skill still exists in ESCO. The importer sets it.

Search only returns skills that are **enabled AND active**, and never skill groups. Matching uses whatever skills a student or project already has, enabled or not.

## 2. Frontend: the endpoints

All endpoints need a logged-in user (session cookie from `POST /login?useCookies=true`). The dev proxy (`ehb-connect.client/src/proxy.conf.js`) forwards `/api` and `/login` to the API, so use **relative URLs**: the browser then sends the cookie by itself.

| Method | URL | Who may call it |
|---|---|---|
| GET | `/api/skills/search?q=&take=` | every logged-in user |
| GET | `/api/projects/{projectId}/match` | every logged-in user (always about themselves) |
| GET | `/api/projects/{projectId}/candidates?take=` | the project's owner(s) and admins |
| GET | `/api/projects/{projectId}/candidates/{userId}` | the project's owner(s) and admins |
| PUT | `/api/admin/skills/enabled` | admins |
| PUT | `/api/admin/skills/collections/enabled` | admins |

"Owner(s)" = `Project.OwnerId`, or a project member with `MemberRole.Owner`. A regular member is **not** an owner.

### Status codes

| Code | Means | Body |
|---|---|---|
| 200 | OK | the DTO |
| 400 | invalid input (see the limits per endpoint) | `ValidationProblemDetails`: `{ "title": "One or more validation errors occurred.", "status": 400, "errors": { "Q": ["…"] } }` |
| 401 | not logged in, or the session expired | empty |
| 403 | logged in, but not allowed (not the owner, not an admin) | empty |
| 404 | project, student or collection not found | `{ "message": "Project not found" }` (or `Student not found`, `Collection not found`, `User not found`) |

A hidden or deactivated student answers **exactly the same 404** as a student that doesn't exist. That's on purpose (privacy), so don't try to tell them apart in the UI.

### Search: `GET /api/skills/search`

For autocomplete. Searches the English name, the Dutch name and all English and Dutch alternative labels.

- `q`: required, 2–100 characters (after trimming). `%`, `_` and `[` are searched literally.
- `take`: 1–20, default 10.
- Order: exact name first, then names starting with `q`, then labels starting with `q`, then the rest; shorter names first.

```http
GET /api/skills/search?q=ms%20sql&take=3
```
```json
[{ "skillId": 1819, "name": "SQL Server", "nameNl": "SQL Server", "matchedLabel": "MS SQL Server" }]
```
`matchedLabel` is the alternative label that matched, so you can show *SQL Server (MS SQL Server)*. It's `null` when the name itself matched:

```http
GET /api/skills/search?q=postgres&take=3
```
```json
[{ "skillId": 13576, "name": "PostgreSQL", "nameNl": "PostgreSQL", "matchedLabel": null }]
```

Errors: `q=a` → 400 (`"Q": ["The field Q must be a string with a minimum length of 2 and a maximum length of 100."]`), `take=21` → 400, not logged in → 401.

### Your own score: `GET /api/projects/{projectId}/match`

How well the logged-in user fits a project. No user id in the URL: the server takes it from the session.

```http
GET /api/projects/1/match
```
```json
{
  "projectId": 1,
  "student": {
    "id": "edb3183d-bdae-46b1-b6fa-1d934f609f77",
    "firstName": "Lena", "lastName": "Test",
    "campus": "Kaai", "programme": "Toegepaste Informatica",
    "availability": null, "profileUpdatedAt": "2026-12-13T11:52:19.9177704"
  },
  "score": 0.433,
  "missingRequiredCount": 0,
  "skills": [
    {
      "projectSkill": { "skillId": 13576, "name": "PostgreSQL" },
      "isRequired": true, "minLevel": 3,
      "kind": "Sibling", "score": 0.5, "relationScore": 0.5, "levelFactor": 1,
      "matchedBy": { "skillId": 5978, "name": "MySQL" },
      "via": { "skillId": 5340, "name": "database management systems" },
      "explanation": "Matched via MySQL → database management systems ← PostgreSQL: both are kinds of database management systems."
    },
    {
      "projectSkill": { "skillId": 1432, "name": "Angular" },
      "isRequired": false, "minLevel": null,
      "kind": "SameGroup", "score": 0.3, "relationScore": 0.3, "levelFactor": 1,
      "matchedBy": { "skillId": 1706, "name": "JavaScript" },
      "via": { "skillId": 14537, "name": "software and applications development and analysis" },
      "explanation": "Matched via JavaScript: same skill group as Angular (software and applications development and analysis)."
    }
  ]
}
```

How to read it:
- `score`: 0 to 1 for the whole project. Here (2 × 0.5 + 1 × 0.3) / 3 = 0.433: required skills count double.
- `skills`: one entry per project skill, required ones first. Show `explanation` to the user; it's always filled in (English).
- `kind`: `Exact`, `ParentChild`, `Sibling`, `EssentialRelation`, `SameGroup` or `None`.
- `matchedBy`: the student's skill that matched (`null` for `None`). `via`: the shared parent or group (`null` otherwise).
- `levelFactor` < 1: the student's level is below `minLevel`; the explanation then ends with e.g. *"Level 1 of 3 required."*
- Levels are numbers: 1 Beginner, 2 Intermediate, 3 Advanced, 4 Expert.

Errors: unknown project → 404 `{"message":"Project not found"}`, not logged in → 401.

### Ranked candidates: `GET /api/projects/{projectId}/candidates`

For the project owner: students ranked by score, best first. `take` 1–50, default 20.

```http
GET /api/projects/1/candidates?take=5
```
```json
{
  "projectId": 1,
  "candidates": [
    { "projectId": 1, "student": { "id": "edb3183d-…", "firstName": "Lena", "…": "…" }, "score": 0.433, "missingRequiredCount": 0, "skills": [ "…same as above…" ] }
  ]
}
```
Each candidate has the same shape as `/match`. Never in the list: hidden profiles, deactivated accounts, non-students, the project's owner and members, and students who score 0.

Errors: someone who isn't an owner or admin → 403, unknown project → 404, `take=51` → 400.

### One candidate: `GET /api/projects/{projectId}/candidates/{userId}`

Same response as `/match`, for one student, also when the score is 0. Owners and admins only (others → 403). A hidden, deactivated, non-student or unknown user → 404 `{"message":"Student not found"}`.

### Curation (admins): `PUT /api/admin/skills/enabled`

```http
PUT /api/admin/skills/enabled
Content-Type: application/json

{ "skillIds": [1432, 5340, 999999], "isEnabled": true }
```
```json
{ "requested": 3, "updated": 0, "unchanged": 2, "notFound": 1, "groupsIgnored": 0 }
```
- `skillIds`: 1–1,000 ids; duplicates count once. `isEnabled` is **required** (a body without it → 400, so it can never mean "disable" by accident).
- Groups are never changed (`groupsIgnored`). Unknown ids are counted in `notFound`, not an error.
- The change is visible in the next search. No cache to clear.

### Curation (admins): `PUT /api/admin/skills/collections/enabled`

Enables or disables every skill in an ESCO collection: `Digital` (1,284 skills), `Green`, `Language`, `ESCO transversal skill groups`, `Research`, `DigComp`.

```http
PUT /api/admin/skills/collections/enabled
Content-Type: application/json

{ "collection": "Language", "isEnabled": true }
```
```json
{ "requested": 359, "updated": 359, "unchanged": 0, "notFound": 0, "groupsIgnored": 0 }
```
Unknown collection → 404 `{"message":"Collection not found"}`. Not an admin → 403.

### Angular: a typed service

The app imports `HttpClientModule` in `app-module.ts`, so `HttpClient` can be injected anywhere. Put the service in e.g. `src/app/services/skills-api.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface SkillSearchResult {
  skillId: number;
  name: string;
  nameNl: string | null;
  matchedLabel: string | null; // the label that matched, e.g. "MS SQL Server"; null when the name matched
}

export interface SkillRef { skillId: number; name: string; }

export interface PublicProfile {
  id: string;
  firstName: string;
  lastName: string;
  campus: string;
  programme: string;
  availability: string | null;
  profileUpdatedAt: string;
}

export type MatchKind = 'Exact' | 'ParentChild' | 'Sibling' | 'EssentialRelation' | 'SameGroup' | 'None';

export interface SkillMatch {
  projectSkill: SkillRef;
  isRequired: boolean;
  minLevel: number | null;
  kind: MatchKind;
  score: number;
  relationScore: number;
  levelFactor: number;
  matchedBy: SkillRef | null;
  via: SkillRef | null;
  explanation: string;
}

export interface Match {
  projectId: number;
  student: PublicProfile;
  score: number;
  missingRequiredCount: number;
  skills: SkillMatch[];
}

export interface CandidateRanking { projectId: number; candidates: Match[]; }

export interface CurationResult {
  requested: number;
  updated: number;
  unchanged: number;
  notFound: number;
  groupsIgnored: number;
}

@Injectable({ providedIn: 'root' })
export class SkillsApi {
  private readonly http = inject(HttpClient);

  search(q: string, take = 10): Observable<SkillSearchResult[]> {
    return this.http.get<SkillSearchResult[]>('/api/skills/search', { params: { q, take } });
  }

  myMatch(projectId: number): Observable<Match> {
    return this.http.get<Match>(`/api/projects/${projectId}/match`);
  }

  candidates(projectId: number, take = 20): Observable<CandidateRanking> {
    return this.http.get<CandidateRanking>(`/api/projects/${projectId}/candidates`, { params: { take } });
  }

  candidate(projectId: number, userId: string): Observable<Match> {
    return this.http.get<Match>(`/api/projects/${projectId}/candidates/${encodeURIComponent(userId)}`);
  }

  setEnabled(skillIds: number[], isEnabled: boolean): Observable<CurationResult> {
    return this.http.put<CurationResult>('/api/admin/skills/enabled', { skillIds, isEnabled });
  }

  setCollectionEnabled(collection: string, isEnabled: boolean): Observable<CurationResult> {
    return this.http.put<CurationResult>('/api/admin/skills/collections/enabled', { collection, isEnabled });
  }
}
```

`params: { q, take }` lets Angular encode the values; never glue user input into the URL yourself.

**Autocomplete** (a component declared in `AppModule`, which already imports `ReactiveFormsModule`): wait until the user stops typing, skip anything under 2 characters, and cancel the previous request:

```ts
import { Component, inject } from '@angular/core';
import { FormControl } from '@angular/forms';
import { debounceTime, distinctUntilChanged, map, of, switchMap } from 'rxjs';
import { SkillsApi } from '../../services/skills-api';

@Component({
  selector: 'app-skill-picker',
  standalone: false,
  template: `
    <input [formControl]="query" placeholder="Search a skill (min. 2 characters)" />
    <ul>
      @for (skill of results$ | async; track skill.skillId) {
        <li>{{ skill.name }} @if (skill.matchedLabel) { <small>({{ skill.matchedLabel }})</small> }</li>
      }
    </ul>
  `
})
export class SkillPicker {
  private readonly skills = inject(SkillsApi);
  readonly query = new FormControl('', { nonNullable: true });

  readonly results$ = this.query.valueChanges.pipe(
    debounceTime(250),
    map(q => q.trim()),
    distinctUntilChanged(),
    switchMap(q => q.length < 2 ? of([]) : this.skills.search(q))
  );
}
```

**Handling errors**, e.g. on a candidates page:

```ts
load(projectId: number): void {
  this.skills.candidates(projectId).subscribe({
    next: ranking => this.candidates = ranking.candidates,
    error: (e: HttpErrorResponse) => {
      this.error =
        e.status === 401 ? 'Please log in again.' :
        e.status === 403 ? 'Only the project owner can see candidates.' :
        e.status === 404 ? 'This project no longer exists.' :
        'Something went wrong. Try again later.';
    }
  });
}
```

Show skill names and explanations with `{{ }}` interpolation (Angular escapes them), never with `[innerHTML]` (dev rule 10). Hide owner-only buttons for others if you like, but the API decides: a hidden button is UX, not security.

## 3. Backend: using the services

All services are registered in `Skills/SkillsServiceCollectionExtensions.cs` (`builder.Services.AddSkillsApi(...)` in `Program.cs`). Just inject them.

| Service | Lifetime | Use it for |
|---|---|---|
| `ProjectMatchingService` | scoped | matching students and projects (with the privacy rules) |
| `SkillSearchService` | scoped | autocomplete (`SearchAsync(term, take, ct)`) |
| `SkillCurationService` | scoped | enabling/disabling skills |
| `ISkillGraphProvider` (`SkillGraphCache`) | singleton | the cached skill graph |
| `IMatchingService` (`HierarchyMatchingService`) | singleton | the bare algorithm |

### `ProjectMatchingService`

| Method | Returns | Notes |
|---|---|---|
| `GetProjectAsync(projectId, userId, ct)` | `ProjectAccessInfo?`: `ProjectId`, `OwnerId`, `CallerIsOwner` | `null` = project doesn't exist. Use `CallerIsOwner` for the owner check |
| `MatchSelfAsync(projectId, userId, ct)` | `MatchDto?` | The user's own score. `null` = user doesn't exist. Doesn't check that the project exists: call `GetProjectAsync` first |
| `MatchCandidateAsync(projectId, studentId, ct)` | `MatchDto?` | `null` = not found **or** may not be matched (hidden, deactivated, not a student) |
| `RankCandidatesAsync(project, take, ct)` | `CandidateRankingDto` | Takes the `ProjectAccessInfo` from `GetProjectAsync`. Leaves out hidden, deactivated, non-students, owner, members, score 0 |

**The service does no access checks.** Whether the caller may see candidates is the controller's job (owner or admin), see `ProjectMatchingController.AuthorizeOwnerOrAdminAsync`.

Example: a controller that returns the caller's score for a project:

```csharp
[Route("api/projects/{projectId:int}/fit")]
[ApiController]
[Authorize]
public class ProjectFitController : ControllerBase
{
    private readonly ProjectMatchingService _matching;
    private readonly UserManager<User> _userManager;

    public ProjectFitController(ProjectMatchingService matching, UserManager<User> userManager)
    {
        _matching = matching;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Get(int projectId, CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);   // from the session cookie, never from the request
        if (userId is null)
        {
            return Unauthorized();
        }

        var project = await _matching.GetProjectAsync(projectId, userId, cancellationToken);
        if (project is null)
        {
            return NotFound(new { message = "Project not found" });
        }

        var match = await _matching.MatchSelfAsync(projectId, userId, cancellationToken);
        return match is null ? NotFound(new { message = "User not found" }) : Ok(match.Score);
    }
}
```

For an owner-or-admin check in your own code: `project.CallerIsOwner || (await _authorization.AuthorizeAsync(User, Policies.Admin)).Succeeded` (inject `IAuthorizationService`). For admin-only endpoints: `[Authorize(Policy = Policies.Admin)]`. Don't compare `Role == "Admin"` yourself.

### `IMatchingService` + the graph, directly

Use these only when `ProjectMatchingService` doesn't fit, e.g. scoring skills that aren't stored yet ("what if I add MySQL to my profile?"). Then **you** are responsible for passing only skills that may be used (confirmed Offered skills of a student who may be matched).

```csharp
public sealed class SkillGapService
{
    private readonly ISkillGraphProvider _graphs;
    private readonly IMatchingService _matcher;

    public SkillGapService(ISkillGraphProvider graphs, IMatchingService matcher)
    {
        _graphs = graphs;
        _matcher = matcher;
    }

    public async Task<MatchResult> CompareAsync(
        IEnumerable<StudentSkill> has, IEnumerable<ProjectSkillRequirement> needs, CancellationToken cancellationToken)
    {
        var graph = await _graphs.GetGraphAsync(cancellationToken);   // cached; cheap after the first call
        return _matcher.Match(graph, has, needs);
    }
}
```
Register it in `AddSkillsApi`: `services.AddScoped<SkillGapService>();`. Calling it:

```csharp
var result = await skillGap.CompareAsync(
    has: [new StudentSkill(SkillId: 5978, Level: 3)],                                       // MySQL, Advanced
    needs: [new ProjectSkillRequirement(SkillId: 13576, IsRequired: true, MinLevel: 3)],    // PostgreSQL
    cancellationToken);
// result.Score == 0.5, result.Skills[0].Kind == MatchKind.Sibling
// result.Skills[0].Explanation == "Matched via MySQL → database management systems ← PostgreSQL: ..."
```

- `StudentSkill(SkillId, Level, IsConfirmed = true)`: level 1–4 or `null`; unconfirmed skills are ignored.
- `ProjectSkillRequirement(SkillId, IsRequired = true, MinLevel = null, Weight = null)`: each skill at most once, weight > 0.
- `MatchResult`: `Score` (0–1), `MissingRequiredCount`, `Skills` (one `SkillMatch` per requirement, in the order you passed them). To turn it into the API's DTO: `MatchDtoMapper.ToDto(...)`.
- Always get the graph from `ISkillGraphProvider`. Never build a `SkillGraph` from the database yourself (see pitfalls). `Invalidate()` forces a reload on the next request; you only need it if your code changes the catalogue in the web app itself.

## 4. Local setup

The skills tables aren't in a migration yet (the baseline migration comes later). So you test with a **separate dev database**, created from the model. Your normal `EHBConnect_DB` stays as it is.

**1. Create the database** (from the repo root, Windows PowerShell). First the model's SQL script:

```powershell
dotnet ef dbcontext script -p ehb-connect.Server -o skills-schema.sql
```
Then create `EHBConnect_SkillsDev` in LocalDB and run the script in it:

```powershell
$db = "EHBConnect_SkillsDev"
$server = "Server=(localdb)\MSSQLLocalDB;Integrated Security=True"

$conn = New-Object System.Data.SqlClient.SqlConnection "$server;Database=master"
$conn.Open()
$cmd = $conn.CreateCommand(); $cmd.CommandText = "CREATE DATABASE [$db]"; $cmd.ExecuteNonQuery() | Out-Null
$conn.Close()

$conn = New-Object System.Data.SqlClient.SqlConnection "$server;Database=$db"
$conn.Open()
foreach ($batch in ((Get-Content -Raw skills-schema.sql) -split '(?m)^\s*GO\s*$')) {
    if ($batch.Trim()) { $cmd = $conn.CreateCommand(); $cmd.CommandText = $batch; $cmd.ExecuteNonQuery() | Out-Null }
}
$conn.Close()
"Created $db"
```
(Or open `skills-schema.sql` in Visual Studio's SQL Server Object Explorer on a new, empty database and run it there.) Delete `skills-schema.sql` afterwards; don't commit it. Starting over: drop the database in SQL Server Object Explorer and repeat.

**2. Point the app at it**, in every terminal you use (it overrides `appsettings.json` for that terminal only; nothing to commit):

```powershell
# PowerShell
$env:ConnectionStrings__DefaultConnection = "Server=(localdb)\MSSQLLocalDB;Database=EHBConnect_SkillsDev;Trusted_Connection=True;MultipleActiveResultSets=true"
```
```bash
# Git Bash
export ConnectionStrings__DefaultConnection='Server=(localdb)\MSSQLLocalDB;Database=EHBConnect_SkillsDev;Trusted_Connection=True;MultipleActiveResultSets=true'
```
Don't put it in `launchSettings.json` or `appsettings.json`: those are committed.

**3. Import ESCO:**

```powershell
dotnet run --project ehb-connect.Server -- import-esco --dry-run    # download + compare, write nothing
dotnet run --project ehb-connect.Server -- import-esco              # the real import
```
| Option | What it does |
|---|---|
| `--dry-run` | Downloads (or reads the cache), prints the plan, writes nothing |
| `--offline` | Cache only, no network. Fails if a page isn't cached |
| `--refresh` | Downloads every page again and overwrites the cache |
| `--no-database` | Dry run against an empty catalogue: no database needed |
| `--allow-mass-deactivation` | Allows deactivating more than 5% of the skills (only after checking why) |
| `--help` | All options |

The first download takes about 7.5 minutes and fills the cache in `%LOCALAPPDATA%\ehb-connect\esco-cache` (about 84 MB). After that, `--offline` imports in about 20 seconds. Expected result: `skills/groups: 14579 inserted` and `Import done.`. Running it again changes nothing.

**4. Start the app** (same terminal, so it uses the dev database): `dotnet run --project ehb-connect.Server --launch-profile https`. This also starts Angular through the SPA proxy.

**5. Enable skills and make yourself an admin.** Everything is imported **disabled**, so search returns nothing yet. Register through the app (or `POST /api/auth/register`), then run in SQL Server Object Explorer on `EHBConnect_SkillsDev`:

```sql
-- 1. Make your own account an admin (dev database only)
UPDATE Users SET Role = 'Admin' WHERE Email = 'sam@example.com';

-- 2. Enable a collection without the API (or use PUT /api/admin/skills/collections/enabled)
UPDATE Skills SET IsEnabled = 1
WHERE Kind = 1 AND SkillId IN (SELECT SkillId FROM SkillCollections WHERE Collection = 'Digital');
```
The role applies on your next request, no new login needed.

**6. Test data for matching.** There are no endpoints for projects or user skills yet, so add them in SQL. Use fictitious accounts only (dev rule 15):

```sql
-- 3. A project owned by Sam that needs PostgreSQL (required, level 3) and Angular (optional)
DECLARE @owner nvarchar(450) = (SELECT Id FROM Users WHERE Email = 'sam@example.com');
DECLARE @student nvarchar(450) = (SELECT Id FROM Users WHERE Email = 'lena@example.com');

INSERT INTO Projects (Name, Description, Status, StartDate, EndDate, CreatedAt, OwnerId)
VALUES ('Test project', 'Fictitious test project', 0, '2027-02-01', '2027-05-31', SYSUTCDATETIME(), @owner);
DECLARE @project int = SCOPE_IDENTITY();

INSERT INTO ProjectSkills (ProjectId, SkillId, IsRequired, MinLevel)
SELECT @project, SkillId, 1, 3 FROM Skills WHERE Name = 'PostgreSQL' AND Kind = 1;
INSERT INTO ProjectSkills (ProjectId, SkillId, IsRequired, MinLevel)
SELECT @project, SkillId, 0, NULL FROM Skills WHERE Name = 'Angular' AND Kind = 1;

-- 4. Lena offers MySQL (Advanced = 3) and JavaScript (Intermediate = 2)
--    Intent 1 = Offered, Source 1 = SelfDeclared
INSERT INTO UserSkills (UserId, SkillId, Intent, Level, Source, IsConfirmed)
SELECT @student, SkillId, 1, 3, 1, 1 FROM Skills WHERE Name = 'MySQL' AND Kind = 1;
INSERT INTO UserSkills (UserId, SkillId, Intent, Level, Source, IsConfirmed)
SELECT @student, SkillId, 1, 2, 1, 1 FROM Skills WHERE Name = 'JavaScript' AND Kind = 1;

SELECT @project AS ProjectId;
```
Logged in as Sam, `GET /api/projects/1/candidates` now returns Lena with score 0.433 (the example in section 2). Run all four parts in one go: the `DECLARE`s only live for one batch.

## 5. Changing the algorithm

All scores, weights and penalties live in **`ehb-connect.Matching/MatchingOptions.cs`**; the formulas are in its comment and in `HierarchyMatchingService.cs`.

| Option | Default | Meaning |
|---|---|---|
| `ExactScore` | 1.0 | same skill |
| `ParentChildScore` | 0.7 | one is a direct broader skill of the other |
| `SiblingScore` | 0.5 | they share a broader skill |
| `EssentialRelationScore` | 0.4 | ESCO says one is essential for the other |
| `SameGroupScore` | 0.3 | same skill group |
| `DefaultWeight` | 1.0 | weight of a project skill without its own `Weight` |
| `RequiredWeightMultiplier` | 2.0 | required skills count this many times |
| `MissingRequiredThreshold` | 0.0 | a required skill scoring ≤ this counts as missing |
| `MissingRequiredPenalty` | 0.25 | each missing required skill multiplies the score by 0.75 |
| `LevelShortfallPenalty` | 0.25 | score lost per level below `MinLevel` |
| `UnknownLevelFactor` | 0.5 | factor when the project wants a level but the student gave none |

**To try other values without a code change**, add a `Matching` section to `appsettings.json` (or `appsettings.Development.json`). Only the values you set change:

```json
"Matching": {
  "SiblingScore": 0.6
}
```
The values are checked at startup: a score outside 0–1 or a weight ≤ 0 stops the app with *"Matching options are out of range (see MatchingOptions)."* To change the defaults for everyone, change `MatchingOptions.cs` in a PR and explain why.

**A different algorithm:** implement `IMatchingService` in `ehb-connect.Matching` (pure C#, no EF, no packages) and swap the registration in `AddSkillsApi`. Controllers don't change.

**Tests to run:**

```powershell
dotnet test ehb-connect.Matching.Tests/ehb-connect.Matching.Tests.csproj                        # the algorithm (65 tests)
dotnet test ehb-connect.Server.Tests/ehb-connect.Server.Tests.csproj -p:SkipClientBuild=true     # API, cache, privacy (100 tests)
```
Changing a default will break tests that check exact scores (e.g. `MatchingApiTests.The_owner_gets_students_ranked_by_score` expects 1.0, 0.5, 0.367). That's intended: update the expected values in the same PR, so the reviewer sees the effect.

## 6. Rules and pitfalls

- **User id from the session, always** (dev rule 2): `_userManager.GetUserId(User)`. Never take "who am I" from the URL, query or body. `/match` has no user id in its URL for that reason.
- **Access checks in the controller.** `ProjectMatchingService` doesn't check who's asking. Before showing candidates: owner (`CallerIsOwner`) or admin (`Policies.Admin`), otherwise `Forbid()`.
- **Load the whole graph, including groups and disabled skills.** Use `ISkillGraphProvider`. A graph built from enabled skills only would break matching: siblings and groups run through skills users can't pick, and `SkillGraph` refuses links to ids it doesn't know.
- **Don't filter matching on `IsEnabled`.** Disabling a skill must not change existing projects' scores (design decision 11). `IsEnabled AND IsActive` is a search filter only.
- **Privacy rules for matching** (SAT 3, R10): never return hidden profiles (`IsVisible = false`), deactivated (locked-out) accounts or non-students; answer them with the same 404 as an unknown user. Only confirmed Offered skills count (not LookingFor, not unconfirmed course suggestions). `ProjectMatchingService` does this; if you query users yourself, you must too.
- **No e-mails in DTOs** (dev rule 6, R10, SAT 5). Use `PublicProfileDto` for other users. E-mail is only visible after an accepted contact request.
- **DTOs in, DTOs out.** Never return an entity (`User`, `Skill`, …) from a controller.
- **Validate input on the server** with attributes on the request DTO (`[Required]`, `[StringLength]`, `[Range]`), even if Angular validates too.
- **No raw SQL.** EF LINQ only. For `LIKE` with user input use `EF.Functions.Like` with `LikePattern.Escape(...)`, as `SkillSearchService` does.
- **State changes via PUT/POST/PATCH/DELETE**, never GET (dev rule 11).
- **New packages** (dev rule 14): name them in the PR with the reason, use stable versions that match the rest (`10.0.x` for Microsoft packages), and run `dotnet list package --vulnerable --include-transitive`. `ehb-connect.Matching` and `ehb-connect.Esco` have **no** packages; keep it that way.
- **Test data is fictitious** (dev rule 15): `@example.com` addresses, no real names or student numbers.
- **Don't commit** your dev connection string, `skills-schema.sql` or the ESCO cache.

## 7. FAQ

**A skill isn't found in search.**
1. Is it enabled and active? `SELECT SkillId, Name, Kind, IsEnabled, IsActive FROM Skills WHERE Name LIKE '%postgres%'`. Imported skills start disabled: enable it (section 4, step 5).
2. Is it a group (`Kind = 2`)? Groups never appear in search.
3. Is the word really in ESCO? Labels come from ESCO: "MSSQL" finds nothing, "MS SQL" finds *SQL Server*. Check `SELECT * FROM SkillLabels WHERE Label LIKE '%sql server%'`.
4. Is `q` at least 2 characters, and is `take` high enough?

**I ran an import, but the app still shows the old data.**
The app checks for a new import at most once a minute. Wait a minute, or restart the app. In development you can check more often: `"SkillGraph": { "CheckInterval": "00:00:10" }` in `appsettings.Development.json`. Also check that the import and the app use the same database (the environment variable is per terminal). A change made by hand in SQL (a renamed skill) isn't noticed: restart the app after one.

**A match score is 0.**
- Does the project have skills? A project without `ProjectSkills` scores 0 for everyone and ranks nobody.
- Does the student have **confirmed Offered** skills? LookingFor and unconfirmed (`IsConfirmed = 0`) skills don't count.
- Is there any relationship? A project skill with no shared parent, group or essential relation to any of the student's skills scores 0 (`kind: "None"`). Read the `explanation`: *"No matching skill for …"*.
- Students with score 0 are left out of the candidates list on purpose. Use `/candidates/{userId}` to see their per-skill explanation.
- A student missing from the list entirely may be hidden, deactivated, not a student, or the project's owner or member.

**I get 403 on `/candidates`.**
Only the project's owner(s) and admins may see candidates. Check that you're logged in as `Project.OwnerId` (or a member with `MemberRole.Owner`; a regular member gets 403), or that your account has `Role = 'Admin'`. A deactivated admin also gets 403. 401 instead of 403 means you're not logged in (or the cookie expired): log in again with `POST /login?useCookies=true`.
