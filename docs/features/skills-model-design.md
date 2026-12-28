# EhB Connect — Skills model design

Status: decisions taken 2026-12-11 (point 3 still to confirm) · Author: Tom (tech lead)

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
| 7 | "LookingFor" | **Keep it.** `UserSkill.Intent` = Offered / LookingFor (renamed from the old `SkillType` to avoid clashing with ESCO's skill/knowledge type). Still kept on purpose after #57 removed `UserSkill.Type` from `main` (confirmed 2026-12-28); matching ignores LookingFor for now |
| 8 | Occupations that disappear from ESCO | **Deactivate, like skills.** `Occupation` gets `IsActive` + `LastSyncedAt`; never deleted |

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
2. **Separate sync state from curation:** `IsActive` = still exists in ESCO (importer); `IsEnabled` = visible in our app (devs). Only enabled skills appear in autocomplete.
3. **`EscoUri` nullable** with a filtered unique index, so EhB-specific skills fit in.
4. **No unique index on `Name`.** ESCO doesn't guarantee unique labels; `EscoUri` is the identity, `Name` gets a normal index. `Name` length 256.
5. **`Category` is dropped**; the hierarchy replaces it (check the frontend for usages first).

## Architecture
Current reality: one backend project, `ehb-connect.Server`, holding models, `ApplicationDbContext` and controllers. We don't move the models now: that would churn teammates' code (e.g. PR #43) for little gain at this stage.

| Project | Type | Responsibility | Depends on |
|---|---|---|---|
| `ehb-connect.Server` | ASP.NET Core | Models, DbContext, controllers; loads the skill graph and calls the matcher; hosts the ESCO importer | Matching |
| `ehb-connect.Matching` | Class library (new) | The matching algorithm. Pure C#: no EF, no HTTP, own input/output types | nothing |
| `ehb-connect.Matching.Tests` | xUnit (new) | Matcher tests on a hand-built skill graph | Matching |

- **Importer** lives in Server as an admin-only job: a CLI mode (e.g. `dotnet run -- import-esco`) or an admin endpoint, never on app startup. No separate console project, because it would have to reference the web project.
- **Later (optional):** extract `ehb-connect.Data` (models + DbContext) once the team agrees. Then the importer can become its own console app.

### Rules
- **The matcher never queries the database.** Server loads the skill graph, maps it to the matcher's own types, and caches it in memory; refresh after an import or a curation change.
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
| `SkillLabel` | SkillId, Label, Language, IsPreferred | Synonyms for search ("MSSQL" finds "SQL Server") |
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
- Project score = weighted average. Required skills weigh more; a missing required skill is penalised.
- Factor in level (`UserSkill.Level` vs `ProjectSkill.MinLevel`).
- Exact formulas (penalty size, level shortfall) are proposed in the matcher PR and kept in the options object.
- **Explainability:** every match says *why* ("matched via PostgreSQL → database management systems").
- Later: use LookingFor (students who want to learn a skill a project offers), co-occurrence from `OccupationSkill`, or embeddings, without schema changes.

## Curation
- Default: everything imported with `IsEnabled = false`.
- First enabled set: ESCO *Digital* collection + transversal skills + skills found in the ECTS mapping.
- Devs adjust later (admin endpoint or seed script). Admin and match endpoints get role checks per the security rulebook.

## Build order
1. **PR 1:** data model (entities + configuration in Server) + `ehb-connect.Matching` + tests, and the `SkillsModel` migration (see Migration). No network.
2. **PR 2:** importer (check ESCO paging and rate limits against the live API first).
3. **PR 3:** API: load and cache the graph, expose match and curation endpoints.
4. ~~Baseline migration once the team agrees on the model.~~ Done in PR 1, because #63 already added migrations to `main`.
5. EhB layer: once the ECTS data arrives.

## Import notes
- About 14k skill calls + about 3k occupation calls. At about 4 concurrent requests with polite delays it takes a while, but it runs once and the on-disk cache makes reruns free.
- Insert order: skills/groups first, then hierarchy, relations and occupation links.
