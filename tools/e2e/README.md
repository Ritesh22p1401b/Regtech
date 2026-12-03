# End-to-end driver (IIS Express)

This is a small C# Web Forms client. It loads each page, keeps the cookies, ViewState and event validation, and posts the form as a browser would. It replaced the per-phase shell scripts, which were lost with the session scratchpad. `tools` is in `hiddenSegments`, so the site never serves this folder.

- `Setup.cs` builds a synthetic world through the app itself. It creates a platform admin through `/Setup` (which works only while the user table is empty), two organisations, the members, a commercial bank and a small finance bank with branches, and a concurrent-audit engagement with its team.
- `Checks.cs` runs the Phase 8 checks: procedures, workpapers, review, the concurrent-auditor register and tenant isolation. Each later phase adds a `Checks.PhaseN.cs` partial, called from `Run`.
- `Checks.Phase9.cs` covers analytics: it uploads fixture extracts from `tests/Regtech.Tests/Analytics/Fixtures` through an evidence request (`Browser.Upload`, multipart), then imports, validates, accepts, runs rules, disposes, samples and checks isolation.
- `Checks.Phase12.cs` (security) and `Checks.Release.cs` (the published Release site) are described under Run below.
- `Checks.Phase10.cs` covers findings: the evidence rule, review notes and four-eyes approval, escalation before issue, the client response and remediation, verification and closure, the tracker, report generation and partner sign-off, and isolation. It links the Phase 9 CSV as evidence, so it runs after Phase 9.
- Repeater field names: a repeater with a `HeaderTemplate` numbers its items from `ctl01`, because the header takes `ctl00`.

## Run

Always use a **separate, empty database**. Never use the dev database `ReguAudit`. The setup cannot run against a database that already has users, because `/Setup` answers 404 there.

```powershell
# 1. Point the site at a throwaway database (restore the file afterwards)
Copy-Item connectionStrings.config $env:TEMP\connectionStrings.config.bak
(Get-Content connectionStrings.config) -replace 'Database=ReguAudit;', 'Database=ReguAudit_E2E;' | Set-Content connectionStrings.config
.\tools\Update-Database.ps1                      # creates ReguAudit_E2E and applies every migration

# 2. Run the site (Debug build)
& "C:\Program Files\IIS Express\iisexpress.exe" /path:"$PWD" /port:8095 /systray:false

# 3. In another shell
cd tools\e2e
dotnet run -- setup      # once per fresh database; writes state.json (git-ignored, holds the generated password)
dotnet run               # the checks; exit code 0 = all passed

# 4. Afterwards
Copy-Item $env:TEMP\connectionStrings.config.bak connectionStrings.config
sqlcmd -S . -Q "ALTER DATABASE ReguAudit_E2E SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ReguAudit_E2E"
```

- The checks change data and are not idempotent. For a clean run, drop the database, migrate it again, delete `state.json`, then run `setup` again.
- Set `REGUAUDIT_E2E_BASE` to use a different URL. The default is `http://localhost:8095`.
- Phase 8 result on 2026-12-02: 80/80.
- Phase 9 result on 2026-12-02: 122/122 (80 + 42).
- Phase 10 result on 2026-12-02: 175/175 (122 + 53).
- Phase 11 result on 2026-12-02: 198/198 (175 + 23). Phase 11 uploads files from `tests/Regtech.Tests/Validation/Pack`.
- Phase 12 result on 2026-12-03: 231/231 (198 + 33). Phase 12 checks headers and cookies, MFA enrolment, two-step sign-in (replay, recovery codes), the admin users and security pages, and MFA reset. It enrols and then resets the outsider's MFA, so the outsider ends with none.
- **Release checks** (`dotnet run -- release`, 17 checks, run after the main checks on the same database): publish with `Properties/PublishProfiles/FolderProfile.pubxml`, copy a `connectionStrings.config` for `ReguAudit_E2E` into the drop (delete it afterwards), serve the drop over HTTPS with an IIS Express config whose site binds `https :44361:localhost` (ports 44300–44399 carry the IIS Express dev certificate), then set `REGUAUDIT_E2E_BASE=https://localhost:44361` and `REGUAUDIT_E2E_RELEASE_SITE=<drop folder>`. The posture check briefly edits the drop's `Web.config` and restores it. 2026-12-03: 17/17.
- After changing code in `src/`, rebuild the web project with MSBuild before running the checks. `dotnet build` of the tests does not update the site's `bin\`.
