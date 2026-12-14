# MyPet — Playwright Test E2E

Human authorized publishing the existing E2E installation on main on 2026-11-10. This directory reuses the installed @playwright/test **1.65.0**, pinned by package.json and package-lock.json. It does not add an application or .NET project.

From this directory, use `npm.cmd ci` to restore the lockfile on Windows, then `npm.cmd test` to run implemented specs. `npm.cmd run test:headed` and `npm.cmd run test:ui` are optional interactive modes. On other shells, use the equivalent npm commands.

There are currently **no application specs in this bootstrap**. This commit is tooling setup, not a browser PASS or G02 implementation. Add the G02 configuration/specs only after the scoped implementation GO. Use a native MyPet host with the intended source SHA/database/principal; do not attach an unrelated development server or claim mocked flows prove SQL persistence.

Interactive inspection uses the separately installed global `playwright-cli`. Its global skill is at `%USERPROFILE%/.agents/skills/playwright-cli/SKILL.md` on the current machine; neither the global installation nor node_modules belongs in Git. Read that skill before using CLI workflows. Playwright MCP is not project tooling; historical MCP evidence elsewhere is preserved as history.

Keep node_modules, reports, test-results, `.playwright-cli` snapshots and authenticated `.auth` state out of Git. Traces can contain cookies and request data: retain privately; publish only safe screenshots and result summaries. Test data needs ownership and approved SQL scope. CLI capability does not authorize protected source, authentication bypass, provider sends or unowned data changes.

References: [Playwright Test CLI](https://playwright.dev/docs/test-cli), [configuration](https://playwright.dev/docs/test-configuration).
