#!/usr/bin/env node
// .claude/hooks/guard.mjs: PreToolUse guard for Claude Code in EhB Connect (decision 0002, layer 2).
// Applies to everyone who runs Claude Code in this repo. It blocks only what nobody should do
// through an agent:
//   - push, merge, approve/review, comment, or call the GitHub API from an agent
//   - read secrets (.env*, user secrets, appsettings.*.json)
//   - edit anything under .claude/ (an agent must not loosen its own guardrails)
// Exit code 2 = block; the message on stderr is shown to the agent.
// Owner: Tom. Change only through a PR (CODEOWNERS). Test: node .claude/hooks/guard.test.mjs

import { readFileSync } from "node:fs";

const BASH_RULES = [
  [/\bgit\b[^;&|\n]*\bpush\b/i, "git push is reserved for humans"],
  [/\bgh\s+pr\s+(merge|review|comment|close|edit|ready)\b/i, "changing a PR on GitHub (merge, review, comment, close, edit) is reserved for humans"],
  [/\bgh\s+(api|release|secret|variable|ruleset)\b/i, "the gh api/release/secret/variable/ruleset commands are reserved for humans"],
  [/\bgh\s+repo\s+(edit|delete|rename|archive)\b/i, "changing repo settings is reserved for humans"],
  [/\bgh\s+workflow\s+(run|enable|disable)\b/i, "running or toggling workflows is reserved for humans"],
  [/(^|[\s"'\/\\=])\.env(\.[\w.-]+)?(?=$|[\s"'])/i, "reading .env files is blocked (secrets)"],
  [/appsettings\.[\w-]+\.json/i, "reading appsettings.*.json is blocked (may hold secrets)"],
  [/usersecrets|secrets\.json|user-secrets\s+list/i, "reading user secrets is blocked"],
  [/\$env:|\bGet-ChildItem\s+env:|\bgci\s+env:|\bprintenv\b|^\s*env\s*$/im, "dumping environment variables is blocked (may hold secrets)"],
  [/\.claude[\/\\]/i, "shell access to .claude/ is blocked (guardrails are edited by humans only)"],
];

const SECRET_PATH = [
  [/(^|[\/\\])\.env(\.[\w.-]+)?$/i, "reading .env files is blocked (secrets)"],
  [/(^|[\/\\])appsettings\.[\w-]+\.json$/i, "reading appsettings.*.json is blocked (may hold secrets)"],
  [/usersecrets|(^|[\/\\])secrets\.json$/i, "reading user secrets is blocked"],
];

const GUARD_DIR = /(^|[\/\\])\.claude[\/\\]/i;

export function check(event) {
  const tool = event?.tool_name ?? "";
  const input = event?.tool_input ?? {};

  // Shell tools: Bash (Git Bash) on systems with Git for Windows, PowerShell otherwise.
  if (tool === "Bash" || tool === "PowerShell") {
    const cmd = String(input.command ?? "");
    for (const [re, why] of BASH_RULES) if (re.test(cmd)) return why;
    return null;
  }

  const path = String(input.file_path ?? input.notebook_path ?? input.path ?? "");

  if (["Edit", "Write", "MultiEdit", "NotebookEdit"].includes(tool)) {
    if (GUARD_DIR.test(path)) return "editing .claude/ is blocked (guardrails are edited by humans only, through a PR)";
    for (const [re, why] of SECRET_PATH) if (re.test(path)) return why.replace("reading", "writing");
    return null;
  }

  if (["Read", "Grep", "Glob"].includes(tool)) {
    for (const [re, why] of SECRET_PATH) if (re.test(path)) return why;
    if (/\.env\b|appsettings\.[\w-]+\.json|usersecrets/i.test(input.glob ?? "")) return "searching secret files is blocked";
    return null;
  }

  return null;
}

function main() {
  let event;
  try {
    event = JSON.parse(readFileSync(0, "utf8"));
  } catch {
    // Fail closed: if we can't read the event, block.
    process.stderr.write("BLOCKED by .claude/hooks/guard.mjs: could not parse the tool event.\n");
    process.exit(2);
  }
  const why = check(event);
  if (why) {
    process.stderr.write(
      `BLOCKED by .claude/hooks/guard.mjs (decision 0002): ${why}. ` +
        "You don't have authority for this. Tell the user what you wanted to do and let them do it.\n",
    );
    process.exit(2);
  }
  process.exit(0);
}

// Run only when executed directly (not when imported by the test file).
if (process.argv[1]?.replace(/\\/g, "/").endsWith("/guard.mjs")) main();
