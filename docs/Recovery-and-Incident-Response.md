# CEMS — Outage/restore runbook and security incident playbook

## Part A — Outage and restore runbook

**Symptoms covered:** generic Error page (HTTP 500) for many users, lost SQL connection, migration mismatch,
empty or unavailable Event catalog.

### A1. First safe (non-destructive) checks

1. Note the time, affected URL and the **Reference** shown on the Error page (correlates with server logs).
2. Check host health / application status page; confirm the running artifact (commit + SHA-256) matches the approved release.
3. Read restricted application logs for that reference: `Microsoft.AspNetCore.HttpLogging` (status/duration) and the exception entry. Do not copy secrets into tickets.
4. Confirm database identity and reachability with the **minimum** privilege (runtime login): server name, database name, firewall.
5. Compare `__EFMigrationsHistory` with `dotnet ef migrations list` for the deployed commit.
6. Escalate to the DBA / host operator if the database is unreachable or the schema does not match. **Escalation owner:** ___

### A2. Isolated restore (authorized by DBA / host operator only)

1. Choose the recovery point; record backup identity and time.
2. Restore to a **separate** database (never over production during diagnosis).
3. Read-back checks: sample Events (status, owner), current Registrations count per Event ≤ Capacity, Identity users and roles, Category relationships, last row of `__EFMigrationsHistory`.
4. Decide with the data owner whether to repoint the application. Treat restored data as sensitive.

Local rehearsal (LocalDB, fictional data):

```sql
BACKUP DATABASE [CampusEventsDb] TO DISK = N'C:\Temp\cems-rehearsal.bak' WITH INIT;
RESTORE FILELISTONLY FROM DISK = N'C:\Temp\cems-rehearsal.bak';
RESTORE DATABASE [CampusEventsDb_Restore] FROM DISK = N'C:\Temp\cems-rehearsal.bak'
  WITH MOVE N'<logical data name>' TO N'C:\Temp\CampusEventsDb_Restore.mdf',
       MOVE N'<logical log name>'  TO N'C:\Temp\CampusEventsDb_Restore_log.ldf';
SELECT COUNT(*) FROM [CampusEventsDb_Restore].dbo.Events;
SELECT TOP (1) MigrationId FROM [CampusEventsDb_Restore].dbo.__EFMigrationsHistory ORDER BY MigrationId DESC;
```

Delete the `.bak` and the restored database after the rehearsal.

**Azure SQL:** database → **Restore** (point-in-time) to a **new** database name such as `cemsdb-restore-test`;
run the same read-back checks with the Query editor; delete the restored database afterwards. Confirm in the
wizard that the restore target uses the free offer or is deleted immediately, because a restored copy can be billable.

**RPO** (max tolerable data loss): ___ · **RTO** (target time to usable service): ___ · Approved by: ___

## Part B — Security incident playbook: privileged account misuse

**Scenario:** an Administrator account unexpectedly grants itself `Organizer`, then reads a foreign Event roster.

| Phase | Action | Owner |
| --- | --- | --- |
| Detect | Security events `OrganizerGrant by X on User/X: Succeeded` followed by `ForeignRosterRead by X on Event/N`. | Operations |
| Contain | Remove the Organizer role (and, if approved, Administrator) from account X; reset its password; invalidate sessions (update security stamp). | Security owner |
| Preserve | Export only the bounded security-event lines and HTTP metadata for the window (IDs, times, trace IDs). No roster copies. | Operations |
| Investigate | Was the account compromised or misused? Which rosters (Event IDs) were read? From where/when? | Security owner |
| Credentials / keys | Decide on rotating the SQL runtime credential or Data Protection keys if compromise extends beyond the account. | Host operator |
| Escalate | Inform the data/privacy owner (instructor/institution) with Event IDs affected; notification follows institutional policy. | Security owner |
| Recover | Restore correct role memberships; verify with a fresh sign-in; monitor events. | Administrator of record |
| Review | Post-incident review: should self-grant require a second person? Record decisions. | All |

## Rehearsal record

| Date | Scenario | Participants (roles) | Environment | Observations | Next actions |
| --- | --- | --- | --- | --- | --- |
| ___ | ___ | ___ | ___ | ___ | ___ |
