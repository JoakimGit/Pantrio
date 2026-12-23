# Pantrio

Personal recipe and inventory app: a password-protected React SPA backed by a .NET 11 Minimal API and Azure SQL.

This project uses pnpm, not npm, for JavaScript packages in `src/Pantrio.Web` and `tests/Pantrio.Web.E2E`. Run the full stack locally with `aspire start` (or F5 with the Aspire VS Code extension), and see `README.md` for setup, commands, and configuration.

For TypeScript conventions, see docs/TYPESCRIPT.md

## Agent skills

### Issue tracker

Issues live in GitHub Issues for `JoakimGit/Pantrio` (via the `gh` CLI); external PRs are not a triage surface. See `docs/agents/issue-tracker.md`.

### Triage labels

Defaults: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context — one `CONTEXT.md` + `docs/adr/` at the repo root. See `docs/agents/domain.md`.
