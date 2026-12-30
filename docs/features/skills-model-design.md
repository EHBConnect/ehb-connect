# EhB Connect — Skills model design

Status: decisions taken 2026-12-11 (point 3 still to confirm), importer decisions 8–10 and skills API decisions 11–14 taken 2026-12-13, decision 15 taken 2026-12-28, decision 16 taken 2026-12-29 · Author: Tom (tech lead)

**Using the skills system** (endpoints, services, local setup, FAQ)? See the [developer guide](skills-developer-guide.md). This document explains *why* it is built this way.

## Why
Skills are the core of the matching system. A flat list of skill names only supports exact matches ("SQL" = "SQL"). To match well, we need to know how skills relate ("PostgreSQL" is a kind of "database management systems"). ESCO already models this, so we import the structure, not just the names.

## Decisions
| # | Question | Decision |
|---|---|---|
| 1 | Custom skills? | **ESCO + EhB only.** Skills come from ESCO, or from EhB courses when ESCO has no fit. Users can't create skills. `EscoUri` nullable, `Source` = Esco / EhB |
| 2 | Skill levels? | **Yes, 4 levels**: Beginner, Intermediate, Advanced, Expert. On `UserSkill`, optional `MinLevel` on `ProjectSkill` |
| 3 | Course-inferred skills | **Proposal: with confirmation.** The app suggests skills from passed courses; the student accepts, removes or sets a level. *To confirm with the team.* |
| 4 | Occupations | **Import now**, decide later how matching uses them |
| 5 | First load | **API importer** (automatable, pinned to v1.2.0, cached on disk). No CSV |
| 6 | Architecture | **Matcher as a separate pure class library + test project.** Models stay in `ehb-connect.Server` for now; extracting a data project is a later, team-coordinated refactor. See Architecture |
| 7 | "LookingFor" | Kept in the model, not exposed: every UserSkill defaults to Offered; no endpoint, DTO or UI sets LookingFor, and matching only uses Offered. To be decided by the team when skill exchange comes up; enabling it needs no migration. |
| 8 | Occupations that disappear from ESCO | **Deactivate, like skills.** `Occupation` gets `IsActive` + `LastSyncedAt`; never deleted |
| 9 | Links that disappear from ESCO | **Link tables mirror ESCO.** Hierarchy, relations, labels, collections and occupation skills that ESCO dropped are removed (only rows where both ends are ESCO items), and a run that would delete more than 5% of one table stops. Skills and occupations themselves are never deleted |
| 10 | Where the importer code lives | **Separate pure library `ehb-connect.Esco`** (download, cache, parsing, dedup, sync plan) + `ehb-connect.Esco.Tests`. Server only runs the command and applies the plan with EF. See ESCO importer |
| 11 | Disabled or inactive skills in matching | **Matching uses existing user and project skills as they are.** `IsEnabled AND IsActive` only filters what users can pick (search). Otherwise disabling a skill would silently change existing projects' scores |
| 12 | Refreshing the cached graph | **Version stamp, checked at most once a minute** (skill count, highest id, newest `LastSyncedAt`, link counts). Picks up a CLI import without a restart. Curation needs no refresh: `IsEnabled` isn't in the graph. See Skills API |
| 13 | Who sees matches | Your own score: every logged-in user. Ranked candidates: the project's owner and admins. Hidden (`IsVisible = false`) and non-student profiles are never matched; the owner isn't ranked. A lockout doesn't hide a student (decision 15). See Skills API |
| 14 | Endpoint tests | **`WebApplicationFactory` + in-memory SQLite**, with the real cookie login. Two packages, test project only (dev rule 14) |
| 15 | What a lockout affects | **Logging in, nothing else** (2026-12-28). #57 removed deactivation, so a lockout only means failed logins, and anyone can cause one with 5 wrong passwords. It doesn't hide a student from matching and doesn't take an admin's rights away. Deleted accounts need no extra check: since #58 the security stamp is checked on every request, so their session ends at once |
| 16 | Who sets the weight of a project skill | **The matcher, not users** (2026-12-29, review of #56). A project owner only chooses required or optional; no endpoint, DTO or UI sets `ProjectSkill.Weight`. The column stays, normally null. The matcher uses the default weight for null and for invalid values (≤ 0, NaN, infinite or above 10), because a huge weight would overflow and make the score NaN |

## What ESCO gives us (checked against the live API, v1.2.0)
- **13,939 skills** in total.
- Per skill: `preferredLabel` (en + nl in one call), `alternativeLabel` (synonyms), `description`, skill type (`skill` / `knowledge`), reuse level (transversal → cross-sector → sector-specific → occupation-specific).
- Relationships per skill:
  - `broaderSkill` / `narrowerSkill`: skill-to-skill hierarchy. Example: SQL → *query languages*; *database management systems* → MySQL, PostgreSQL, NoSQL, …
  - `broaderHierarchyConcept`: the skill group it belongs to (e.g. *software and applications development and analysis*)
  - `isEssentialForSkill` / `isOptionalForSkill`: skill-to-skill dependencies
  - `isEssentialForOccupation` / `isOptionalForOccupation`: which roles need it
  - `isInScheme`: collections such as *Digital* (useful for curation)

## Key design choices
1. **Import the full ESCO catalogue** (all skills, groups, hierarchy, relations, occupations), not a subset.
2. **Separate sync state from curation:** `IsActive` = still exists in ESCO (importer); `IsEnabled` = visible in our app (devs). Only enabled and active skills appear in autocomplete; matching uses existing user and project skills regardless (decision 11).
3. **`EscoUri` nullable** with a filtered unique index, so EhB-specific skills fit in.
4. **No unique index on `Name`.** ESCO doesn't guarantee unique labels; `EscoUri` is the identity, `Name` gets a normal index. `Name` length 256.
5. **`Category` is dropped**; the hierarchy replaces it (check the frontend for usages first).

## Architecture
Current reality: one backend project, `ehb-connect.Server`, holding models, `ApplicationDbContext` and controllers. We don't move the models now: that would churn teammates' code (e.g. PR #43) for little gain at this stage.

| Project | Type | Responsibility | Depends on |
|---|---|---|---|
| `ehb-connect.Server` | ASP.NET Core | Models, DbContext, controllers; loads the skill graph and calls the matcher; runs the `import-esco` command and applies its plan with EF | Matching, Esco |
| `ehb-connect.Matching` | Class library (new) | The matching algorithm. Pure C#: no EF, no HTTP, own input/output types | nothing |
| `ehb-connect.Matching.Tests` | xUnit (new) | Matcher tests on a hand-built skill graph | Matching |
| `ehb-connect.Esco` | Class library (new) | ESCO download (retry, cache), parsing, dedup and the sync plan. Pure C#: no EF, no ASP.NET, no NuGet packages | nothing |
| `ehb-connect.Esco.Tests` | xUnit (new) | Importer tests on recorded ESCO responses and hand-built items; no network, no database | Esco |
| `ehb-connect.Server.Tests` | xUnit (new) | Skills API: graph loading and caching, matching rules, and the endpoints on the real app with an in-memory SQLite database | Server |

- **Importer** runs as an admin-only CLI mode of Server (`dotnet run --project ehb-connect.Server -- import-esco`), never on app startup and not an endpoint. No separate console project, because it would have to reference the web project. The logic lives in `ehb-connect.Esco`, so it's tested without a database.
- **Later (optional):** extract `ehb-connect.Data` (models + DbContext) once the team agrees. Then the importer can become its own console app.

### Rules
- **The matcher never queries the database.** Server loads the skill graph, maps it to the matcher's own types, and caches it in memory. It's rebuilt after an import (decision 12); a curation change needs no rebuild.
- The matcher sits behind `IMatchingService`, so the scoring strategy can be replaced without touching controllers.
- Matcher input: skill graph + the student's confirmed Offered skills (with levels) + the project's skills (required, min level, weight). Output: a score plus an explanation per project skill.
- Scoring weights and penalties live in one options object, easy to tune.

### Why not a separate service
The matcher needs the skill graph and user data, so a separate service would mean duplicating data or calling back into the API, plus extra deployment, networking and auth. If it's ever needed, wrapping `ehb-connect.Matching` in a small API is a straightforward move.

## Tables

### Catalogue (filled by the importer)
| Table | Columns | Purpose |
|---|---|---|
| `Skill` | SkillId, EscoUri?, Name (256), NameNl?, Description?, Kind (Skill / Group), EscoSkillType (skill / knowledge), ReuseLevel?, Source (Esco / EhB), IsActive, IsEnabled, LastSyncedAt | Skills **and** skill groups in one table, so the hierarchy is one tree |
| `SkillLabel` | SkillId, Label, Language, IsPreferred | Synonyms for search ("MS SQL" finds "SQL Server" through the label "MS SQL Server") |
| `SkillHierarchy` | ParentSkillId, ChildSkillId, Type (BroaderSkill / BroaderGroup) | The tree. A skill can have more than one parent |
| `SkillRelation` | FromSkillId, ToSkillId, Type (Essential / Optional) | Skill-to-skill dependencies |
| `Occupation` | OccupationId, EscoUri, Name, NameNl, IsActive, LastSyncedAt | ESCO roles. Deactivated, never deleted (decision 8) |
| `OccupationSkill` | OccupationId, SkillId, IsEssential | Which skills belong together in a role |
| `SkillCollection` | SkillId, Collection (Digital, Transversal, …) | Curation helper |

Self-referencing link tables (`SkillHierarchy`, `SkillRelation`) use restricted delete behaviour (SQL Server rejects multiple cascade paths). Skills are never deleted anyway, only deactivated.

### App side
| Table | Columns | Purpose |
|---|---|---|
| `UserSkill` | UserId, SkillId, Intent (Offered / LookingFor), Level?, Source (SelfDeclared / Course / Endorsed), IsConfirmed | What a student can do or wants to learn. Level required for Offered, optional for LookingFor |
| `ProjectSkill` | ProjectId, SkillId, IsRequired, MinLevel?, Weight? | What a project needs |

### EhB layer (once the ECTS data is available)
| Table | Columns | Purpose |
|---|---|---|
| `Course` | CourseId, Code, Name, Credits | ECTS course |
| `ProgrammeCourse` | Programme, Track, Year, CourseId | Where a course sits in a programme |
| `CourseSkill` | CourseId, SkillId, Confidence | Result of the ECTS → ESCO mapping |

`CourseSkill` gives (a) the first set of enabled skills, and (b) suggested user skills: a student who passed *Data Essentials* is offered SQL (`Source = Course`, `IsConfirmed = false` until they accept).

## Migration
One migration, `SkillsModel`, on top of `UpdateProjectModels` (#63). It covers the model changes of all three skills PRs. Apply it with `dotnet ef database update --project ehb-connect.Server`.

EF's scaffold was edited by hand, so rows that already exist keep their meaning:

| Change | Existing rows |
|---|---|
| `SkillLevel` gets a fourth level: Expert moves from 3 to 4, and 3 now means Advanced | `UserSkill` and `ProjectSkill` levels 3 become 4 |
| `ProjectSkill.RequiredLevel` becomes `MinLevel` (nullable) | Renamed, so values are kept. 0 ("not set") becomes null (no minimum) |
| New `Skill` columns | `Kind` = Skill, `Source` = EhB, active and enabled, so they stay pickable. New skills still start disabled |
| New `UserSkill` columns | `Intent` = Offered, `Source` = SelfDeclared, confirmed |
| New `ProjectSkill` columns | Required, no `Weight` (the matcher's default) |
| `Skill.Category` dropped | **The data is lost**, on purpose (key design choice 5) |

- A `UserSkill` whose `Level` isn't 1–4 stops the migration (check constraint) and everything rolls back. The app never wrote such rows; fix them by hand.
- **Rolling back** (`Down`) also loses data: LookingFor rows are deleted, Advanced becomes Intermediate, and the ESCO columns and tables go. It fails once the catalogue has names over 100 characters, so roll back before an import, not after.
- Checked on 2026-12-28 on a throwaway LocalDB instance with old-style rows: up, down, up again, the generated idempotent script run twice, and every check constraint on the existing tables.

## How matching could use this (v1, explainable)
For each skill a project asks for, find the best match among the student's confirmed Offered skills:

| Relationship | Score |
|---|---|
| Same skill | 1.0 |
| Direct parent / child (SQL ↔ query languages) | 0.7 |
| Siblings (share any parent: MySQL ↔ PostgreSQL) | 0.5 |
| Essential relation between the two skills | 0.4 |
| Same skill group | 0.3 |
| Otherwise | 0 |

- With several parents, a skill counts as a sibling if it shares **any** parent; the best (highest) score wins.
- Project score = weighted average. Required skills weigh more; a missing required skill is penalised. Users don't set weights (decision 16).
- Factor in level (`UserSkill.Level` vs `ProjectSkill.MinLevel`).
- Exact formulas (penalty size, level shortfall) are proposed in the matcher PR and kept in the options object.
- **Explainability:** every match says *why* ("matched via PostgreSQL → database management systems").
- Later: use LookingFor (students who want to learn a skill a project offers), co-occurrence from `OccupationSkill`, or embeddings, without schema changes.

## Curation
- Default: everything imported with `IsEnabled = false`. The importer never changes `IsEnabled`; a skill that leaves ESCO keeps it but gets `IsActive = false`, so "pickable" (search) means `IsEnabled AND IsActive`. Matching ignores both flags (decision 11).
- First enabled set: ESCO *Digital* collection + transversal skills + skills found in the ECTS mapping.
- Admins adjust it with the curation endpoints, by id or by collection (see Skills API). Every endpoint has role checks per the security rulebook.

## Build order
1. **PR 1:** data model (entities + configuration in Server) + `ehb-connect.Matching` + tests, and the `SkillsModel` migration (see Migration). No network.
2. **PR 2:** importer (`ehb-connect.Esco` + `import-esco` command). ESCO paging and rate limits checked against the live API on 2026-12-13, see ESCO importer.
3. **PR 3:** API: load and cache the graph, expose search, match and curation endpoints. See Skills API.
4. ~~Baseline migration once the team agrees on the model.~~ Done in PR 1, because #63 already added migrations to `main`.
5. EhB layer: once the ECTS data arrives.

## ESCO importer

### What the live API showed (v1.2.0, probed 2026-12-13)
| Listing | Endpoint | Items | Pages of 100 | Per page |
|---|---|---|---|---|
| Skills | `resource/skill?isInScheme=…/member-skills` | 13,939 | 140 | ~1.2 MB, ~2.3 s |
| Groups | `resource/concept?isInScheme=…/skills-hierarchy` | 640 | 7 | ~3 s |
| Occupations | `resource/occupation?isInScheme=…/member-occupations` | 3,039 | 31 | ~4.2 MB, ~20 s |

- **Listing pages embed full records** (checked: same links as fetching one skill). So the import is **178 requests, not ~17,000**.
- **`offset` is a page index, not an item offset.** `offset=20&limit=20` returns items 400–419. The API's own `next` link is wrong (it points to that same `offset=20`), so following it would silently skip 95% of the data. We compute pages 0 … ⌈total/limit⌉−1 ourselves; the page after the last one is empty.
- Paging order is stable between calls.
- One request gives English and Dutch labels and descriptions (`language=en` only picks the response's `title`).
- **No rate-limit headers, no 429 seen.** We did see 500s, and not every 500 is temporary: an unknown version gives `500 ConstraintViolationException` ("Invalid ESCO version"), and one malformed query gave a persistent Solr error.
- Every relationship is stored on both ends (broaderSkill / narrowerSkill, hasEssentialSkill / isEssentialForSkill, an occupation's skills / a skill's occupations).
- Skill groups have two URI shapes: `esco/skill/…` (skill groups, e.g. S1.2) and `esco/isced-f/…` (knowledge groups are ISCED-F fields of education).
- Collections found: Digital (1,284), Green (591), Language (359), ESCO transversal skill groups (125), Research (40), DigComp (25). Structural schemes (member-skills, skills, skills-hierarchy, isced-f) aren't collections.

### First full run (2026-12-13, v1.2.0)
- Cold download: **7.5 minutes** (skills 2.7, groups 0.1, occupations 4.7), no retries needed. Cache: 84 MB.
- Catalogue: 13,939 skills + 640 groups, 3,039 occupations, 20,822 hierarchy links, 5,817 relations, 126,153 labels, 2,424 collection memberships, 128,987 occupation skills.
- Cleanup: 155,626 links seen from both ends merged, 602 duplicate labels merged, 34 pairs both essential and optional (essential kept), 2 self links (in ESCO's data), 5 labels skipped, 0 dangling links.

### How it works
1. **Download** (`EscoApiClient`, `EscoDownloader`): at most **4 requests in flight** (one shared semaphore), a 250 ms pause after each request, and **retries with backoff**: up to 5 attempts, waits of 2 → 4 → 8 → 16 s (±20% jitter, capped at 60 s), the server's `Retry-After` honoured. Retried: timeouts, network errors, 408, 429, 5xx. Not retried: other 4xx and ESCO's "invalid version" 500. One cheap version check before the first download fails fast on a typo.
   Hand-written instead of Polly: no new package, and the whole policy fits on one screen (`EscoRetryPolicy`).
2. **Cache** (`EscoPageCache`): raw responses, gzip, one file per page in `%LOCALAPPDATA%/ehb-connect/esco-cache/v1.2.0/<listing>/limit-100/` (outside the repo; `Esco:CacheDirectory` to change). Written to a temp file and renamed, so an interrupted run never leaves a half page. Raw, so a parser fix needs no new download. A released ESCO version never changes, so the cache never expires (`--refresh` to download anyway).
   Because it never expires, **a page is only cached after it passed validation**: readable JSON, the same total as page 0, the expected number of items, no URI twice, and every item with an ESCO URI and an English name. A page that fails is downloaded again in the next run, also when an older version of the importer had already cached it. Offline, the cache is used as it is.
3. **Completeness check** (`EscoCompleteness`): per listing, the same total on every page, every page full except the last, no URI twice, never 0 items. Otherwise the run stops before writing anything. This is what makes deactivation safe.
4. **Parse and deduplicate** (`EscoPageParser`, `EscoCatalogueBuilder`): English and Dutch only. URIs and labels are compared ignoring case, like SQL Server's default collation, so the unique indexes never see two values the importer thought were different.
   - Links seen from both ends become one row. Hierarchy type follows the parent (group → `BroaderGroup`, skill → `BroaderSkill`).
   - Essential wins when ESCO marks a pair both essential and optional.
   - Labels: trimmed; a preferred label wins over the same alternative; empty or > 256 characters skipped.
   - Self links and links to items we don't have are dropped.
   - Collections are stored by ESCO title (the Digital URI is a bare UUID).
   - An item without an English name or a valid ESCO URI can't be stored. It's **skipped, but remembered**, so the plan doesn't take it for absent.
   - Every merge, drop and shortening is counted in a report printed by every run.
5. **Plan** (`EscoSyncPlanner`, pure): compares the catalogue with what's in the database (ESCO rows only, by URI).
   - New → insert (`IsActive = true`, `IsEnabled = false`). Changed → update. Back in ESCO → reactivate.
   - Absent: the URI isn't in the response at all → `IsActive = false`, **never deleted** (`UserSkill`/`ProjectSkill` rows keep working). Same for occupations.
   - Skipped: in the response, but invalid → **keeps its current state**, with all its links and labels, and is listed as a warning in the run summary (the first 50).
   - Link tables mirror ESCO (decision 9).
   - **Guards:** the completeness check counts items, not what's inside them, so ESCO could send every skill but no relations. The run stops when it would
     - deactivate more than 5% of the active skills (or occupations), unless `--allow-mass-deactivation` is given;
     - delete more than 5% of the existing ESCO rows of one link table (`SkillHierarchy`, `SkillRelation`, `SkillLabel`, `SkillCollection`, `OccupationSkill`), unless `--allow-mass-deletion` is given.

     The version is pinned, so a normal run deactivates and deletes about nothing: a tripped guard almost always means a bad response. Page validation can't see missing links, so those pages may be cached: run again with `--refresh` first. Only a new ESCO version should need the options. They are separate because deactivating keeps the rows and deleting doesn't. The message names every table over the limit.
   - Not guarded: a text field that ESCO sends empty (description, Dutch name) is updated to empty. A run with `--refresh` restores it once ESCO sends it again.
   - EhB skills, links that involve them, and `IsEnabled` aren't in the snapshot, so the importer can't change them.
6. **Apply** (`EscoDatabaseSync`, Server): **one transaction**, in this order: skills/groups → hierarchy → relations → labels (en + nl) → collections → occupations → occupation skills. Change tracking off, `SaveChanges` per 2,000 rows. Updates write only the synced columns, never `IsEnabled`. If anything fails, everything rolls back.

### Running it
```
dotnet run --project ehb-connect.Server -- import-esco --dry-run        # download + compare, write nothing
dotnet run --project ehb-connect.Server -- import-esco                  # the real import
```
Options: `--dry-run`, `--no-database` (dry run against an empty catalogue, no database needed), `--offline` (cache only), `--refresh`, `--allow-mass-deactivation`, `--allow-mass-deletion`, `--help`.
A real import needs the tables of the new model: apply the `SkillsModel` migration first (see Migration). `--no-database` works without it and shows what an import would do.

### Tested (`ehb-connect.Esco.Tests`)
Parsing (on trimmed real ESCO responses), retry and backoff, the 4-request limit, paging and the completeness check, the cache (only validated pages), every dedup rule, and the upsert rules (insert, update, deactivate, reactivate, both 5% guards, skipped items, link changes). No network, no database.
Not unit-tested: the EF part (`EscoDatabaseSync`), because that would need a database package. Checked by hand on 2026-12-13 in a throwaway LocalDB database created from the model's script (`dotnet ef dbcontext script`, no migration):
- First import: all ~300,000 rows in 16 seconds; counts equal the catalogue; no unique index fired.
- Second import: nothing planned, nothing written.
- After simulated drift (enabled skill, changed name, deactivated skill back in ESCO, skill and occupation gone from ESCO, deleted label, stray link and collection, an EhB skill under an ESCO group): the plan was exactly those changes. `IsEnabled` stayed as set, the gone items were deactivated and kept, and the EhB skill, its link and its label were untouched.

Checked again on 2026-12-29 in a throwaway LocalDB database created with the migrations, with altered copies of the cache:
- All skills but no hierarchy links: the run stopped before writing, and all 20,822 links were still there.
- One skill and one occupation without an English name: two warnings, nothing changed; both kept their state, links and labels.

**For PR 3:** a skill that left ESCO can still have `IsEnabled = true`. Autocomplete filters on `IsEnabled AND IsActive`. *Corrected in PR 3:* matching does **not** filter; it uses existing user and project skills as they are (decision 11).

## Skills API (PR 3)

*How to call these endpoints and use the services: [skills-developer-guide.md](skills-developer-guide.md).*

### Endpoints
| Method and path | Who | What |
|---|---|---|
| `GET /api/skills/search?q=&take=` | any logged-in user | Autocomplete. Searches `Name`, `NameNl` and all en/nl labels. Only `IsEnabled AND IsActive` skills, never groups. Order: exact name, name starts with, a label starts with, contains; shorter names first. `q` 2–100 characters (after trimming), `take` 1–20 (default 10) |
| `GET /api/projects/{id}/match` | any logged-in user | Your own score for a project, with the per-skill explanation. User id from the session |
| `GET /api/projects/{id}/candidates?take=` | project owner, admins | Students ranked by score (ties: fewest missing required skills, then user id). Score-0 students are left out. `take` 1–50 (default 20) |
| `GET /api/projects/{id}/candidates/{userId}` | project owner, admins | One student against the project, also when the score is 0 |
| `PUT /api/admin/skills/enabled` | admins | `{ "skillIds": [..], "isEnabled": true }`, 1–1,000 ids. One `UPDATE`; groups ignored; unknown ids counted |
| `PUT /api/admin/skills/collections/enabled` | admins | `{ "collection": "Digital", "isEnabled": true }`. Unknown collection: 404 |

"Project owner" means `Project.OwnerId`: one owner per project, no co-owners or members (#57 removed `ProjectMember`). Curation answers `{ requested, updated, unchanged, notFound, groupsIgnored }` and logs the admin's user id and the counts (R17).

### Authorization per endpoint and role (draft for ASVS 8.1.1)
| Endpoint | Anonymous | Student | Project owner | Admin |
|---|---|---|---|---|
| Search | 401 | ✓ | ✓ | ✓ |
| Own match | 401 | ✓ (own only) | ✓ (own only) | ✓ (own only) |
| Candidates, one candidate | 401 | 403 | ✓ (own projects) | ✓ |
| Curation | 401 | 403 | 403 | ✓ |

- **Admin policy** (`Policies.Admin`, ASVS 8.2.1): reads `User.Role` from the database on every request (same source of truth as `UserController`), so a role change applies at once. It doesn't check lockouts (decision 15). A deleted admin's session ends on the next request, because the security stamp is checked every time (R03, ASVS 7.4.2).
- **Who is never matched** (SAT 3, R10): hidden profiles and non-students. Asking for one of them directly answers the same 404 as a user that doesn't exist. `IsVisible` is the only visibility switch: a lockout is ignored (decision 15). The project's owner isn't ranked. Only **confirmed Offered** skills count.
- **Responses** carry public profile fields only (`PublicProfileDto`, no e-mail, R10 / SAT 5) and skill ids and names.

### Match response (example from the local check, fictitious student)
```json
{
  "projectId": 1,
  "student": { "id": "…", "firstName": "Jonas", "lastName": "Test", "campus": "Kaai", "programme": "Toegepaste Informatica", "bio": null, "availability": "2 days a week", "profileUpdatedAt": "…" },
  "score": 0.46,
  "missingRequiredCount": 0,
  "skills": [
    { "projectSkill": { "skillId": 13576, "name": "PostgreSQL" }, "isRequired": true, "minLevel": "Advanced",
      "kind": "Sibling", "score": 0.5, "relationScore": 0.5, "levelFactor": 1,
      "matchedBy": { "skillId": 5978, "name": "MySQL" }, "via": { "skillId": 5340, "name": "database management systems" },
      "explanation": "Matched via MySQL → database management systems ← PostgreSQL: both are kinds of database management systems." }
  ]
}
```
`minLevel`: Beginner, Intermediate, Advanced or Expert, or null when there's no minimum. A name, like in #61 and #71, so the frontend sees one format; the database and the matcher keep the numbers 1–4. When the level falls short, the explanation says so by name: "Has Beginner, Advanced required." or "No level given, Advanced required."

`kind`: Exact, ParentChild, Sibling, EssentialRelation, SameGroup or None. Scores are rounded to 3 decimals; ranking uses the unrounded values.

### The cached skill graph
- **Load** (`EfSkillGraphSource`): **all** skills (groups, disabled and inactive ones too), the hierarchy and the relations; id, name and kind only. The full ESCO catalogue (14,579 nodes, 20,822 hierarchy links, 5,817 relations) loads in about 0.25 s.
- **Map** (`SkillGraphMapper`, pure): rows → the matcher's `SkillGraph`. A link to an id that wasn't loaded (an import committing during the load) is dropped and counted, not fatal; the next check reloads.
- **Cache** (`SkillGraphCache`, singleton): built on first use, shared by all requests (it's read-only, so no locks for readers), swapped in one step on a rebuild. At most once per `SkillGraph:CheckInterval` (default 1 minute), one request reads the **stamp**: skill count, highest skill id, newest `LastSyncedAt`, hierarchy and relation counts. Every real import sets `LastSyncedAt` on all active ESCO skills, so an import changes the stamp. A failed check or rebuild keeps the old graph and retries after the interval.
- **Not noticed by the stamp:** an edit by hand in SQL that changes a name or moves a link without changing a count. Restart the app after such an edit (or wait for the next import).
- **Curation needs no rebuild:** `IsEnabled` isn't in the graph; search reads it from the database.
- **Configuration** (both optional, validated at startup): `SkillGraph:CheckInterval`, and `Matching:*` for the matcher's scores and weights (`MatchingOptions`).

### Tested (`ehb-connect.Server.Tests`, 97 tests)
- **Unit:** the mapper, the cache (interval, stamp, rebuild, failure, invalidate, one load for concurrent requests), ranking order, response mapping, level names equal to `SkillLevel`, LIKE escaping.
- **Loader** on SQLite: groups, disabled and inactive skills are loaded; the stamp changes on an import-like update and on new rows, not on curation.
- **Endpoints** on the real app (`WebApplicationFactory`, real cookie login, in-memory SQLite): every row of the authorization table, the never-matched rules (SAT 3), a student who stays in the ranking after five wrong passwords, no e-mail in responses (SAT 5), the admin role check per request, a logged-in admin who keeps access after five wrong passwords, a deleted admin whose session ends at once, wildcard input matched literally and invalid input answered with a controlled 400 (SAT 12, 13), and what curation changes.
- SQLite is not SQL Server, so the tests stick to ASCII text. Checked by hand on 2026-12-13 on a scratch LocalDB database (EnsureCreated + offline import + fictitious users): all endpoints, the generated SQL (parameterized LIKE with `ESCAPE`), search 25–40 ms, a ranking 13 ms with the graph cached, enabling the Digital collection (1,284 skills) 0.18 s, and an import by the CLI picked up by the running app within a minute.

### Open points
- **Antiforgery** (decision 0001 card, ASVS 3.5.1, R08) isn't in place yet, so the curation `PUT`s aren't protected by a token. They're covered once the card switches it on for all state-changing endpoints.
- **No endpoints yet for project skills and user skills** (projects have `/api/project` since #63; user skills are in #61, project skills in #71): until they exist, matching can only be tried with seeded data.
- A JSON body of the wrong type gets a 400 whose message names a .NET type (framework default `AllowInputFormatterExceptionMessages`, all endpoints). No stack trace, but Tom decides whether to switch it off.
- `UserController` still has its own `IsAdminAsync`; it could move to the Admin policy.
- A ranking scores all eligible students in memory: fine for a few thousand students; pre-filter in SQL if that grows a lot. No rate limiting on these endpoints yet (R15).
- **Follow-up: one `SkillLevel` converter** that refuses numbers and comma lists; #61/#71 then drop their own attributes. Today those endpoints also accept `3` and `"3"`, and .NET reads `"Beginner, Intermediate"` as Advanced (1 + 2 = 3). `allowIntegerValues: false` on `JsonStringEnumConverter` only stops the numbers, so the comma list needs its own check.
- Explanations are English only.
