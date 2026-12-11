# CEMS — Deployment standard operating procedure (SOP)

Use for every approved change. Record each run in the table at the end. Never paste secret values.

| Stage | Operator action | Required handoff information |
| --- | --- | --- |
| Approve | Confirm change owner, reviewer, target environment and window. Confirm the CI run for the release commit is green. | Approval, release commit, CI run URL, artifact SHA-256 |
| Preflight | Confirm SQL target identity (server + database name), current migration state (`__EFMigrationsHistory`), protected configuration present on the host, service principal, recent backup / recovery point. Re-compute the artifact SHA-256 and compare. | Configuration/privilege references, backup decision, recovery owner |
| Change | Apply the reviewed migration with the **deployment** principal (never the runtime login). Promote the approved Release artifact. Start/restart the app. | Ordered steps, command/environment, change record |
| Verify | Startup OK; `/Events` catalog; Details; Participant register + My Registrations; Organizer Manage/Publish/Cancel; Admin pages; role refusals (403/404); data persists after refresh. | Smoke-test outcomes, schema version, request/trace IDs |
| Respond | If promotion fails: decide redeploy previous artifact, restore database, or escalate. A binary rollback does **not** restore rows removed by a destructive migration. | Trigger, responsible operator, preserved evidence, communications |

## Commands (local rehearsal)

```cmd
git rev-parse HEAD
dotnet publish .\src\CampusEvents\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release
tar -cf .\artifacts\CampusEvents-Release.tar -C .\artifacts\CampusEvents-Release .
certutil -hashfile .\artifacts\CampusEvents-Release.tar SHA256
```

Host settings (values come from the host's protected configuration, never from Git):
`ASPNETCORE_ENVIRONMENT=Production`, `ConnectionStrings__DefaultConnection=<runtime login>`,
optional `DataProtection__KeyRingPath`, optional `Application__TimeZoneId`.

## Go / no-go checklist

- [ ] CI green for the exact commit; test counts recorded
- [ ] Artifact SHA-256 matches the CI job summary
- [ ] Runtime and migration SQL identities are different
- [ ] Secrets only in host configuration; no Development seed accounts deployed
- [ ] HTTPS enforced; cookies `Secure`; Data Protection keys persistent
- [ ] Recent backup or documented recovery point; recovery owner named
- [ ] Operator named for the change window

## Azure specifics (Lesson 10)

1. **Approve:** PR to `main` with green `CEMS CI`.
2. **Preflight:** if the release contains a new migration, add your client IP to the SQL firewall, generate `artifacts\cems-idempotent.sql`, review it, apply with the **SQL admin** connection (README → Schema migrations), check `__EFMigrationsHistory`, remove your IP rule. Otherwise skip.
3. **Change:** merge the PR → `CEMS Azure Deploy` runs CI again, verifies the ZIP SHA-256 and deploys with OIDC.
4. **Verify:** smoke-test step green; run the live checklist in `docs/Project1-Traceability.md`.
5. **Respond:** redeploy the previous good commit with **Actions → CEMS Azure Deploy → Run workflow** from that commit/branch, or `az webapp deploy` with the previous ZIP. A ZIP rollback does not undo a migration.

## Run record

| Date | Operator | Commit | Artifact SHA-256 | Migration applied | Smoke result | Decision |
| --- | --- | --- | --- | --- | --- | --- |
| ___ | ___ | ___ | ___ | ___ | ___ | ___ |
