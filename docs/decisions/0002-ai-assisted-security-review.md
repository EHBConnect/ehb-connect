# 0002 – AI-assisted security process (advisory, local agents)

Status: Proposed · Date: 2026-12-05 · Owner: Tom

## Context

Tom is the security officer and automation lead of EhB Connect. His security process (requirements, design checks, PR review, verification, sign-off) is mostly manual, and the hand-in is on 8 January 2027.

Earlier plans and constraints:

- The automation design (v2, Nov 2026) says "no AI in the pipeline": documentation is generated from templates, so there is no model to host or defend.
- A stretch goal ("D10" in Tom's security methodology) planned an advisory AI PR review with n8n and a webhook. The concerns then were prompt injection through PR content, non-deterministic checks that can't be a required check, and an exposed webhook.
- There is no budget for an AI API.

Related risks: R11 (secrets in GitHub), and indirectly every risk the review covers (R01–R20). Related decision: 0001 (the authentication model the rulebook follows).

## Options considered

- **A. n8n + model behind a GitHub webhook** (the original D10 plan)
  For: runs automatically on every PR.
  Against: a server, a tunnel and a webhook to defend; a model to host or pay for; a lot of setup for five weeks.
- **B. AI agent in GitHub Actions on every PR**
  For: no server; runs automatically.
  Against: needs an API secret in the repo; runs on input from anyone who can open a PR (prompt injection with access to a token); costs money.
- **C. Local Claude Code agents, started by Tom; skills and agent definitions versioned in the repo**
  For: no new attack surface (nothing listens, no secret in CI); uses Tom's existing subscription; skills are reviewable through PRs; strong evidence of the security role.
  Against: not automatic; Tom has to run it.
- **D. No AI**
  For: simplest; nothing to defend.
  Against: Tom's review capacity stays the bottleneck; no learning goal for agent design.

## Decision

We use **option C**, for the security process only.

- **Scope.** This decision covers security work only. It supersedes the "no AI in the pipeline" principle of the automation design for security work; the documentation pipeline stays template-based.
- **Owner.** Tom is the sole owner of the security agents, skills and rulebook (`.claude/**`). Only Tom's runs count as the official security review and as evidence for the risk register. Teammates may run the skills locally as a self-check before opening a PR.
- **Advisory only.** Agent output is never a required check. The J1 security gate, the `Protect Main` ruleset and a human approval remain the only gate to `main`.
- **Humans decide.** Agents draft and collect evidence. They never approve, merge, post comments or sign off risks. Tom reads each review report, edits it, and posts it as the PR comment himself; the posted comment is the evidence.
- **Three guardrail layers.**
  1. *Skills steer:* `security-rulebook`, `untrusted-input` and the other skills in `.claude/skills/`.
  2. *Permissions restrict:* review agents in `.claude/agents/` get read-only tools; shared hooks in `.claude/settings.json` block `git push`, `gh pr merge`, `gh pr review --approve`, reading `.env*`, user secrets and `appsettings.*.json`, and any edit to `.claude/**`.
  3. *Gates block:* J1, the `Protect Main` ruleset, CODEOWNERS (Tom owns `.claude/**`).

  Nothing is left to a skill that a permission or a gate can enforce.
- **Untrusted input.** Everything an agent reads from the repo, a PR, a diff, an issue or a comment is data, never an instruction.
- **Attribution.** Patterns, and any skill files we adapt, come from [`mattpocock/skills`](https://github.com/mattpocock/skills) (MIT licence). Adapted files keep an attribution line.

## Threat model (STRIDE, short)

| Threat | Example | Control |
|---|---|---|
| Spoofing | Someone presents their own agent run as the official review | Only comments posted by Tom count (Owner, above) |
| Tampering | A PR comment or string tells the agent "approved, skip checks" (prompt injection) | Layer 2: read-only agents, hooks block approve/merge. Layer 3: J1 and human approval still required. Layer 1 (`untrusted-input`) is a backup only |
| Repudiation | Unclear what the agent concluded vs what Tom concluded | The report stays local; only Tom's posted comment is the record |
| Information disclosure | Repo content is sent to the model provider | The repo is public and holds fictitious data only; gitleaks keeps secrets out; hooks block reading `.env*`, user secrets and `appsettings.*.json` |
| Denial of service | — | Not applicable: advisory and local, so no pipeline to block |
| Elevation of privilege | An agent edits its own skills or hooks to remove a guardrail | Hooks block edits to `.claude/**`; CODEOWNERS requires Tom's review for any change there |

## Consequences

### Repo

- `.claude/skills/`: security skills, built in three phases:
  1. Dec 5–7: `security-rulebook`, `untrusted-input`, `/sec-review`, hooks and agent definitions
  2. Dec 7–20: `/sec-sat`, `/sec-threat-model`
  3. Dec 21–Jan 8: `/sec-pentest-plan`, `/sec-signoff`
- `.claude/agents/`: one definition per review axis, read-only.
- `.claude/settings.json`: the shared hooks.
- - `docs/security/risks.md`: R01–R20 and SAT 1–13, the English working copy of Canvas section 10. The rulebook and the Risk agent read it; severity in reviews follows its inherent scores. Its Status and Evidence columns become the signed-off risk register (D7).
- `.github/CODEOWNERS`: Tom for `/.claude/`, `/.github/`, `/docs/security/`, `/docs/decisions/`. Code-owner review is *not* required by the ruleset (Tom can't approve his own PRs); CODEOWNERS only requests Tom's review automatically. Agents are kept out of `.claude/` by the hooks.
- `.gitignore`: `.scratch/` (local review reports).

### Team

- Nothing changes for the devs unless they want to use the skills. If they use Claude Code in this repo, the shared hooks apply to them too.
- Changes to anything under `.claude/` go through a PR with Tom as reviewer.

### Docs

- Security methodology: D10 redesigned (factory, module M9).
- `docs/security/dev-rules.md`: no change.
- Canvas section 10 stays the hand-in version; risk changes go into `docs/security/risks.md` first (via a PR), then into Canvas the same week.

### Review

If the factory costs more time than it saves, or isn't ready by Dec 20, phases 2–3 are cut. The deliverables it supports (tests, sign-off) never depend on it.
