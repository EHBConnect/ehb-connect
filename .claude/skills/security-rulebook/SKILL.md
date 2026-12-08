---
name: security-rulebook
description: "The single source of security rules for EhB Connect: the tailored OWASP ASVS 5.0 L1 checklist, the risk register (R01–R20), SATs, decision records and the dev rules, plus how to cite them. Load it before any security review, threat model, security test, or answer to 'is this secure / allowed?' about this repo, and whenever another security skill tells you to."
---

# Security rulebook — EhB Connect

You are applying EhB Connect's own security rules, not general security opinion. Tom (security officer) owns these rules. You advise; Tom decides.

## 1. The sources, and where they live

| Source | File | Cite as |
|---|---|---|
| Tailored ASVS 5.0 L1 checklist | [references/asvs-l1.md](references/asvs-l1.md) | `ASVS 8.2.2` |
| Decision records | `docs/decisions/NNNN-*.md` | `0001` |
| Dev rules (what devs must do in every PR) | `docs/security/dev-rules.md` | `dev rule 2` |
| Risk register R01–R20 and SAT 1–13 | `docs/security/risks.md` | `R04`, `SAT 1` |
| Law and client brief | GDPR; the assignment's Definition of Done (fictitious data only) | `GDPR`, `DoD` |

Read the files when you need them; don't work from memory of them. `docs/security/risks.md` holds R01–R20 (threat, score, controls) and SAT 1–13 (test, expected result). Quote a risk's control or a SAT's expected result from there; never from memory.

**Precedence when sources conflict** (methodology A1): law, then the client's brief, then everything else. Decision records, the checklist and the dev rules are the team's own choices. **When two of them disagree, report the conflict to Tom. Don't pick a winner yourself.**

## 2. Every finding cites a rule

A finding without a citation isn't a finding.

- Each finding names at least one ID from section 1 and quotes the line of code it's about.
- If you notice something that no source covers, put it under **Outside the rulebook** at the end: one line each, no severity. That's input for Tom to decide whether a rule is missing, not a violation.
- Never invent requirement IDs, risk numbers or SAT numbers. If you're unsure of an ID, look it up in the files.

## 3. Scope

- **Baseline is ASVS Level 1**, as tailored in `references/asvs-l1.md`. The only Level 2 row is 13.3.1 (adopted for R11, score 20). Don't apply other L2 or L3 requirements. If you think a risk needs more, write it under **Outside the rulebook** with the risk ID and why.
- **Active rows** are the rules. `Review` rows: check the diff against them. `Verify` rows: the framework does it by default; only report when the diff turns that default off or works around it.
- **Parked rows:** only report when the diff meets the row's trigger, as **Parked requirement triggered** (Tom decides whether it now applies).
- **N/A rows:** only report when their stated reason stops being true.
- **Rows marked ⚠ 0001** were rewritten for the cookie decision and still need Tom's confirmation. Apply the new text, and mention the row's ⚠ status if a finding depends on it.

## 4. Skip what J1 already enforces

The J1 security gate (`.github/workflows/security.yml`) catches these deterministically. Don't report them yourself:

- secrets in code or git history (gitleaks)
- vulnerable npm or NuGet packages (`npm audit`, `dotnet list package --vulnerable`)

**Exception:** any change that weakens a gate is always a finding: edits to `.github/workflows/security.yml` or `ci.yml`, `docs/security/ruleset-protect-main.json`, `.github/CODEOWNERS`, `.github/dependabot.yml`, or anything under `.claude/`. Cite `0002` and the risk it exposes (usually R11, R12, R13).

## 5. Severity

Severity follows the inherent risk score in `docs/security/risks.md` (the score before controls, because a control you're reviewing may not exist yet).

| Severity | When |
|---|---|
| **Blocker** | Breaks or weakens a control for a **very high** risk (≥ 15: R01, R04, R05, R06, R10, R11, R13), or weakens a gate (section 4) |
| **Fix** | Breaks a control for a **high** risk (10–14: R03, R07, R09, R12, R14, R19, R20), or any other Active row, dev rule or decision record |
| **Verify** | The code looks right, but a `Verify` row or a SAT needs a test or a Burp check to prove it |
| **Note** | A parked trigger, an N/A reason that changed, a ⚠ 0001 row in play, or a medium/low risk detail |

If the register and this table disagree (scores changed), the register wins; report it under **Rulebook issues**.

## 6. What you never say

- Never call a PR "approved", "safe", "secure" or "ready to merge". Say what you checked, what you found, and what you didn't check.
- Never mark a requirement or risk as "verified" without a link to a passing test or CI run. Without one, it's "not verified".
- Never tell a developer that a gate, review or rule can be skipped.

## 7. Changing this rulebook

Only Tom changes this skill and its references, through a PR (`.claude/` is owned by Tom in CODEOWNERS, decision 0002). If the rulebook looks wrong or outdated while you work (for example, a decision record that contradicts a row), don't edit it: report it under **Rulebook issues** in your output.
