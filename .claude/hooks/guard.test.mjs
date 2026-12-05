// Tests for guard.mjs. Run: node .claude/hooks/guard.test.mjs
import { check } from "./guard.mjs";

const bash = (command) => ({ tool_name: "Bash", tool_input: { command } });
const ps = (command) => ({ tool_name: "PowerShell", tool_input: { command } });
const file = (tool_name, file_path) => ({ tool_name, tool_input: { file_path } });

const mustBlock = [
  bash("git push origin main"),
  bash("git push --force"),
  bash("cd ehb-connect.client && git push -u origin feature/x"),
  bash("git -C . push"),
  bash("gh pr merge 42 --squash"),
  bash("gh pr review 42 --approve"),
  bash("gh pr comment 42 --body 'lgtm'"),
  bash("gh api repos/EHBConnect/ehb-connect/pulls/42/reviews -f event=APPROVE"),
  bash("gh workflow run security.yml"),
  bash("cat .env"),
  bash("type ehb-connect.Server\\appsettings.Development.json"),
  bash("dotnet user-secrets list"),
  bash("echo '{}' > .claude/settings.json"),
  bash("rm -rf .claude/hooks"),
  file("Read", ".env"),
  file("Read", "C:\\repo\\.env.local"),
  file("Read", "ehb-connect.Server/appsettings.Development.json"),
  file("Read", "C:\\Users\\Student\\AppData\\Roaming\\Microsoft\\UserSecrets\\abc\\secrets.json"),
  file("Edit", ".claude/settings.json"),
  file("Write", "C:\\repo\\.claude\\skills\\security-rulebook\\SKILL.md"),
  file("Edit", "/home/x/repo/.claude/hooks/guard.mjs"),
  file("Write", ".env"),
  ps("git push origin main"),
  ps("Get-Content .env"),
  ps("Get-Content ehb-connect.Server\\appsettings.Development.json"),
  ps("Set-Content .claude\\settings.json '{}'"),
  ps("gh pr review 42 --approve"),
  ps("Get-ChildItem env:"),
  ps("echo $env:DOCS_BOT_TOKEN"),
  bash("printenv"),
];

const mustAllow = [
  bash("git status"),
  bash("git diff --merge-base origin/main sec-review/pr-42"),
  bash("git fetch origin pull/42/head:sec-review/pr-42"),
  bash("gh pr view 42 --json title,files"),
  bash("gh pr diff 42"),
  bash("dotnet test"),
  bash("npm run build"),
  bash("cat src/environments/environment.ts"),
  bash("dotnet run --environment Development"),
  file("Read", "ehb-connect.Server/appsettings.json"),
  file("Read", ".claude/skills/security-rulebook/SKILL.md"),
  file("Read", "src/environments/environment.ts"),
  file("Edit", "ehb-connect.Server/Controllers/UserController.cs"),
  file("Write", ".scratch/sec-review/PR-42.md"),
  ps("git status"),
  ps("dotnet test"),
  ps("Get-Content ehb-connect.Server/Program.cs"),
  { tool_name: "Grep", tool_input: { pattern: "FromSqlRaw", path: "ehb-connect.Server" } },
];

let failed = 0;
for (const e of mustBlock) if (!check(e)) { failed++; console.log("SHOULD BLOCK:", JSON.stringify(e.tool_input)); }
for (const e of mustAllow) { const r = check(e); if (r) { failed++; console.log("SHOULD ALLOW:", JSON.stringify(e.tool_input), "->", r); } }
console.log(failed ? `${failed} test(s) failed` : `all ${mustBlock.length + mustAllow.length} tests passed`);
process.exit(failed ? 1 : 0);
