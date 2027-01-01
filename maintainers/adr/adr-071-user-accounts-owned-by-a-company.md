# ADR-071: User accounts live in the company database, owned by one company, and a session belongs to one company

## Status

**Accepted (2026-12-20)**. The implementation is tracked in
[#755](https://github.com/polhem-dev/polhem/issues/755).

Supersedes the two-phase session of [ADR-012](adr-012-session-company-context.md) (`EnterCompany` and `LeaveCompany`)
and the shared `st_user` of [ADR-062](adr-062-row-level-tenancy.md) decision 1. The rest of both stands.

## Context

`st_user` sits in the common database and is shared by every company, on the idea that an account belongs to a person
and an email address does not repeat. Two problems followed.

**Company data cannot join its users.** `st_employee.user_rowid`, `st_user_role.user_id`, `st_user_query.user_id` and
the owner of a record under record scope `Own` ([ADR-019](adr-019-permission-authorization-model.md)) all point to a
user in another database. A report that shows who created a document has to look the users up one by one in the
application, because no database can join across the two.

**Accounts are managed by each customer, not by the deployment.** A company that signs in through Entra ID or Google
Workspace decides how its accounts are created, disabled and authenticated. One global account per person does not
exist in practice either: a consultant who works for two customers already holds two identities.

Other ERP systems keep users next to the companies they work in. SAP S/4HANA shares the user master among the company
codes of one client; Odoo, Dynamics 365 Finance and Operations, Business Central and NetSuite keep several companies in
one database with their users. Systems with one database per company and a separate system database, such as Dynamics
GP, have the problem Polhem has now.

Polhem deploys in four ways, and the design has to cover all of them:

| Scenario | Companies and databases |
|----------|-------------------------|
| A group in one company database | Several companies of one group share a company database, and a person works in several of them |
| A group across company databases | Each company of a group has its own company database, and a person works in several of them |
| A single company with its own database | One company, one company database |
| Single companies sharing a database | Unrelated companies (trials, small customers) share a company database (ADR-062) |

A table schema belongs to exactly one database scope (`TableSchema/{categoryId}/`, and a FormSchema has one
`CategoryId`), so a table name cannot mean one shape in common and another in a company database.

## Decision

### 1. An account belongs to an owner company, and every company database has `st_user`

`st_user` becomes a company table. Its `sys_company_id` is the **owner company**, added by `ApplyCompanyScope` like on
every company table, so the unique index becomes `(sys_company_id, sys_id)` and unrelated customers can each have an
`admin`. Only the owner company manages the account itself: its name, password, `enabled` flag and external
identities.

Business data always joins the `st_user` of its own database. Whether the rows there are owned by that database or
projected into it (decision 6) makes no difference to a reader.

### 2. The owner company needs no grant; a group account needs one for each other company

An account can always enter its owner company. Only an account that enters another company of its group needs a row
in `st_user_access`, whose `sys_company_id` is the granted company; the granted company decides whether the person may
enter and manages the person's roles and employee data there. For the two single-company scenarios the grant table is
empty.

Only the **head company** of the group grants, only the accounts it owns, and only into companies of its own tenant. A group is a
tenant that has a head company (decision 5), and a deployment holds as many as it has such tenants. Without a head company there are
no grants, which keeps a customer in a shared database from granting itself another customer's users.

Whoever owns an account can set its password. If a subsidiary's account could be granted to the head company, the
subsidiary's administrator could reset that password and enter the head company as that person. So accounts that work in
several companies belong to the head company, which decides where they may enter. The granted company can disable a grant
and enable it again, and assigns the person's roles, but cannot add a grant or change the account.

*(Revised 2026-12-28: a deployment was to hold at most one group, named by the host's settings.)*

*(Revised 2026-12-25: any two companies with the same `group_id` on `st_company` were to be able to grant accounts to
each other. The column is dropped; it never existed in a release.)*

Both the account and the grant carry `enabled`. A disabled account enters no company; a disabled grant stops only that
company and keeps the grant's roles.

### 3. Reads filter by the current company, with one exception for granted group accounts

In a company, the framework's queries on `st_user` (account lists, user pickers, a creator's name) filter by
`sys_company_id` = the current company, as ADR-062 does for every company table. When the current company has granted
group accounts, the framework's built-in `st_user` queries also take the accounts with an enabled grant to it. This is
not a definition concept applications can declare. Account maintenance lists only the accounts the current company
owns.

### 4. Sign-in takes the company to enter, and a session belongs to that company

`Login` takes the company the person wants to enter. It finds where that company's accounts are through `st_company`,
validates the account there, checks the account's and the grant's `enabled` flags, and binds the session to that
company. The company does not change for the lifetime of the session. `EnterCompany` and `LeaveCompany` are removed;
switching companies means signing in again, and a person working in two companies at once holds two sessions.
`CreateSession`, which issues a session without a credential for background work, takes the company in the same way and
serves only the accounts the host lists; external authentication overrides `AuthenticateUser` and signs in with `Login`.

A group account signs in with the company it enters, not with its owner company, so the sign-in screen is the same for
everyone. That requires **login ids unique within one company**, among the accounts it owns and the accounts granted to
it. No index can enforce that: the write paths that create an account and add a grant check it. Two companies of a group
may each have an `admin` as long as neither account is granted to the other. *(Revised 2026-12-25: login ids were to be
unique within the whole group, which would have refused the `admin` every new company starts with.)*

An unknown company and wrong credentials return the same error, and no list of companies is offered before sign-in:
on a shared deployment such a list would tell every customer who the others are. The sign-in screens keep a text box
for the company, prefilled with the last company used, and a single-company deployment hides it and sends its default
company. The lockout tracker keys on the company and the login id together, so two companies' accounts with the same
id do not lock each other out.

### 5. A company belongs to a tenant, and a tenant with a head company is a group

A **tenant** is the organization a company belongs to. `st_tenant` in common holds the tenants, and `st_company.tenant_id` names a
company's. `st_tenant.head_company_id` names the head company, or is empty when the tenant is no group. The tenant is the boundary that
nothing crosses: grants, sign-ins through a grant, the list of companies a head company sees, the lookup of accounts let in, the
projections and their rebuild all stay within one.

| `CommonConfiguration.IsMultiTenant` | Deployment | Tenants |
|---|---|---|
| `false`, the default | Self-hosted, for one organization | One, created by the framework and shown on no screen |
| `true` | Hosted, for several customers | One for each customer, managed by an operator |

- **The setting decides how tenants are managed, never who may enter.** `SysInfo.IsMultiTenant` is for display. Every permission check reads
  the tenant and the head company from common at that moment, not from a setting and not from the cached `CompanyInfo`, so a change takes
  effect on every server without a restart. `CompanyInfo.IsInGroup` and `IsHeadCompany` tell a front end what to show.
- **An empty tenant opens nothing.** A company whose tenant is empty or does not exist stands alone, and two such companies share
  nothing. A head company that is not itself in the tenant counts as none.
- **A change that would strand grants is refused.** While a grant of the head company exists, a disabled one included, its tenant cannot name
  another head company, and the company it opens cannot move to another tenant. Otherwise a grant nobody can see would come back to life when
  the change is undone. The new head company is asked as well, for the same reason. When the database of a head company cannot
  be read, the change is refused, since going on would only guess. The grants are counted before the transaction, so that a
  database that does not answer blocks no sign-in, and again under the lock on the tenant's row. Storing a grant ends with waiting for that
  lock and asking for the head company again: either the change saw the grant, or the grant is taken back. When a
  grant is left behind all the same, the head company still sees it by the company's id and can delete it.
- **A disabled head company lets no granted account in** (decision 6), and disabling it ends those accounts' sessions in the other companies.
- **Only an operator manages tenants.** A tenant's id does not change and a tenant is not deleted, so that no company is left
  pointing at one that is gone.
- **An upgrade gives each company a tenant.** With one organization all go into the only tenant. With several customers each company gets a
  tenant of its own, with its id and name, because putting two into one is what an operator must decide. A tenant of that id that
  already has a company or a head company is not joined; the upgrade reports it.
- **A host for one organization does not start with several tenants**, since no screen would show them. When the
  tenants cannot be read it logs a warning and starts: the check guards the setting, and what keeps tenants apart does not depend on it.

`GroupAccessTests` and `GroupAccessAcrossDatabasesTests` repeat the cases with a company of another tenant, in the same database and in another;
`TenantManagementTests` and `CompanyUserAccessRepositoryTests` pin the refusals, and `TenancyValidationServiceTests` the start.

*(Revised 2026-12-28: groups were for self-hosted and private deployments only. `CommonConfiguration.IsGroupDeployment` and
`BackendConfiguration.HeadCompanyId` were to describe the one group of a deployment, and its host was to stop when the head company
did not exist or was disabled. A hosted deployment could then not offer a group to any of its customers. The settings never existed in a
release.)*

*(Revised 2026-12-27: a further setting, `GroupDatabaseMode`, was to say whether the companies share one database. Decision 6 no
longer needs it: where each company's data is, `st_company` says already. The setting never existed in a release.)*

### 6. The head company's database keeps the accounts and grants, and other databases get projections

Only the head company's accounts work in several companies (decision 2), so one database can always hold them with their grants:
the head company's own. `st_user` and `st_user_access` there are the only copy that decides anything, whether the other companies
are in the same database, in one of their own, or in a mix of both.

| In the head company's database | In the granted company's database |
|--------------------------------|-----------------------------------|
| The account, its password and `enabled`; the grant and its `enabled` | The account's roles and employee; in another database than the head company's, a projection of the account |

A **projection** is a row of `st_user` with `is_projection` set, the account's row id, login id, name and `enabled`, the head
company as `sys_company_id`, and no password. It exists so that business data can join the name inside its own database
(decision 1). Sign-in, the grant checks and the roles never read it, so one that is late or missing affects what a screen shows and
never who may enter. No form writes it.

- **A company's own account comes first.** A sign-in looks in the company's database, and asks the head company's only when the
  company owns no account with the login id. A company therefore signs its own people in while the head company's database is
  unavailable. A wrong password for its own account does not go on to a granted one. When the head company's database does not
  answer, an id the company does not own is refused like a wrong password, counted and audited; an error would tell which ids it
  owns. The time of the answer still can, since only such an id waits for the connection to fail.
- **Login ids across databases are checked, not locked.** Within one database the writers of accounts and grants run one after the
  other. Across two there is no such lock, so an account and a grant written at the same moment can leave one login id twice.
  The company's own account then wins and the granted one does not get in: failing closed on the grant costs one person a call to
  the head company, and the opposite would let the head company's change lock a company's own user out.
- **A grant is stored last.** There is no transaction across databases. Adding a grant first deletes roles left over from an earlier
  one, then writes the projection, then stores the grant; a failure on the way has granted nothing. Deleting one stores the
  deletion first, then ends the sessions, then deletes the roles; a failure of the last step is reported, and the next grant deletes
  them again before it is stored.
- **Projections repair themselves.** One is written with a grant, when the account is saved, and at each successful sign-in. In the
  last two cases a failure is logged and the operation stands. The command `db rebuild-group-accounts`
  writes all of them again. It is no part of `db upgrade`: it repairs data after a database was moved or restored, and needs the
  head company's database, whose outage must not fail the upgrade of the others.
- **Deleting a grant keeps the projection**, since older data still names the person. For the same reason a company that moved to another
  tenant goes on showing the names its own rows refer to, and a projection is not checked against the tenant when a form shows a
  name. It gives a name for a row id the company already stores, and lets nobody in.
- **A disabled head company lets no granted account in**, because its accounts are then read by nobody.

`CompanyUserAccessRepositoryTests` runs its cases with the head company in the same database and in another on every provider, and
`GroupAccessAcrossDatabasesTests` repeats the business-layer cases with one company in the head company's database and one outside it.

*(Revised 2026-12-27: a group across databases was to keep its accounts and grants in common, and its companies were not to mix the
two layouts. Once only the head company grants, its own database can hold them, which leaves one path for both layouts, keeps
password hashes out of common, and lets a company move to a database of its own without moving the accounts.)*

### 7. Table names do not repeat across database scopes

`st_user` and `st_user_access` are company tables, because business data joins the accounts, and common has no table of company
accounts. `deployment_admin` leaves the account: deployment administrators become operator accounts in common (decision 10),
because a deployment administrator is not managed by any one company.

*(Revised 2026-12-27: common was to hold `st_group_user` and `st_group_user_access` for the group across databases. Release 1.17.0
created them empty and nothing used them. Their definitions are removed; an upgrade does not drop the tables.)*

### 8. Company tables refer to users by row id; log tables keep snapshots

A login id is unique only within its owner company, so company tables refer to a user by `sys_rowid`: `st_user_role`,
`st_user_query` and `st_user_query_default` change `user_id` to `user_rowid`.

The log tables are not related to any other table: they keep snapshots only, so that one row is enough to investigate
a problem, and their structure does not change. A group account signs in only to its owner company and to
companies it is granted, and login ids do not repeat among the accounts that can enter one company (decision 4), so the
row's `company_id` and `user_id` identify the account. An
operator's entries record `*` as `company_id` and `company_name`. It is written on purpose, so it cannot be mistaken
for the empty default of a missed value or of an anonymous call, and a company's audit query, which filters on its own
`company_id`, does not return it. *(Revised 2026-12-21: the log tables first were to add the user's row id and owner
company.)*

### 9. Existing data is not migrated

No deployment holds production users yet, so the change ships without a migration: an existing database is rebuilt.
The release notes say so.

### 10. Deployment operators have their own accounts, which enter no company

*Added 2026-12-21. Operators can also sign in through an external provider since
[ADR-073](adr-073-external-sign-in-of-operators.md).*

Deployment administrators sign in with operator accounts in common, `st_operator`, whose ids are unique across the
deployment. An operator account and a company account never cross: `Login` does not accept an operator, and a separate
`OperatorLogin`, which takes an id and a password and no company, does not accept a company account.

An operator session has no company and carries an operator flag, which `IDeploymentAuthorizationService.Can` checks in
place of `st_user.deployment_admin`. Disabling an operator ends its sessions, so a revoke still takes effect at once.
Operators perform deployment-level operations only, such as API keys and cross-company audit reads; a call that needs
a company is refused. Creating, disabling and resetting operators run only on the server itself (`LocalOnly`),
replacing `SetDeploymentAdmin`; an operator may change their own password remotely. The shells sign operators in on a
page of their own.

Other systems draw the same line. SAP keeps its administrators in a separate client, ServiceNow gives maintenance to
a role customers do not manage, and Salesforce and Microsoft let platform staff into a customer's data only after the
customer grants access. Polhem keeps the separation and leaves that grant for later: an operator cannot enter a
company at all.

### 11. Whether a method needs a session and whether the call is local are separate layers

*Added 2026-12-22.*

Each API method declares two things, and each belongs to its own layer:

| Declaration | Question | In process |
|-------------|----------|------------|
| `ApiAccessRequirement` | Does the caller have to be signed in? | Checked as over HTTP: `Authenticated` needs a live access token |
| `ApiProtectionLevel` | How must the payload travel, and may the call come from outside the process (`LocalOnly`)? | Skipped, since there is no transport to protect |

An in-process call without a token used to pass every method, as the host's own. A front end that hosts the backend makes
the same call for a visitor who has not signed in and for a user who has signed out, so no check could tell them from the
host. `ApiAccessValidator.ValidateAccess` therefore checks the access token first, for every call, and only then lets a
local call skip the rest. `ApiAccessValidatorTests` and `InProcessAuthenticationTests` pin this.

- `AddOperator`, `DisableOperator` and `ResetOperatorPassword` are `Authenticated` and stay `LocalOnly`. `CreateSession`
  stays `LocalOnly` and `Anonymous`, since it is what gives a background job its session; the host's list of accounts
  guards it.
- Host code that creates a business object itself, such as the `db operator` command, does not go through the API and is
  not checked by it. Business object methods let it through when it carries no access token. That is the boundary: such
  code runs with everything the host has already.
- The first API key comes from an operator. `db operator add` creates the account, which then signs in and issues the
  key.

A separate client type for the host (a `CreateHost` next to `CreateLocal`) was considered and dropped: it would have kept
a way through the API without a session, which is what this decision removes.

### 12. Ending a session reaches every server through cache-notify

*Added 2026-12-22.*

Each server caches the sessions it serves, so deleting the `st_session` row ends a session only where nothing is cached.
A session ends before its expiry by its own sign-out, by an end of every session of an account or of an account's
sessions in one company, by a change of the account's password, or because its company, or the head company that owns
its account, was disabled; an operator's sessions end when the account is disabled or gets a new password.
`ISessionRepository` has a method for each of these.

*(Revised 2026-12-28: disabling a company was not listed. It ends every session in the company, and for a head company
also the sessions of its accounts in the companies they were granted to.)*

- **`st_session` names the account.** `user_rowid` and `company_id`, indexed together, hold the account and the company
  of each session; an operator's row holds the `st_operator` row id and `*`. They repeat what the seed holds, so that
  an account's sessions are found by an index and not by searching the XML.
- **Each ended session is announced under its own key**, `SessionInfo:` plus the hash that keys its `st_session` row
  ([ADR-017](adr-017-db-cache-invalidation.md)). The hash cannot be turned back into the token, so the notify table
  holds nothing that signs anybody in. A key per account was rejected: it would also expire the sessions the account
  keeps, and under a key provider that cannot rebuild a session (`SupportsSessionRebuild`) those would be lost.
- **The delete and the announcement commit together.** When the announcement fails, the session is not deleted and the
  call fails; it never ends on one server only while reporting success. A session is announced only when its row was
  deleted, so ending it twice announces it once. An account's sessions are ended one transaction at a time: a server
  reads back only a few seconds behind the newest announcement it has seen, and one long transaction could commit its
  announcements too late to be read.
- **A session loaded while it is being ended does not stay cached.** The cache takes the notify version before it reads
  the row, so an entry stored after the announcement arrived expires on its next read. The request that was loading it
  may still be answered.
- **The server that ends the session drops it itself**, through `ISessionInfoService.RemoveByStorageKey`, without waiting
  for a poll. The repository reports each session as it ends and not at the end of the call, so a failure half way does
  not leave an ended session in that server's cache. With cache-notify turned off only this has an effect, which is right for a single process only; the
  announcement is written all the same, so `st_cache_notify` has to exist.
- **The announcements do not pile up.** Unlike the keys of other caches, these are never used again. The expired session
  cleanup (`SessionCleanupOptions`, on by default) deletes the ones older than two days, which is longer than any session the framework issues, and each server
  forgets the versions it observed after two hours. A poll reads only recent rows, by the index on the update time.

`SessionEndPropagationTests` (two caches over one database) and `SessionRepositoryEndTests` (every provider) pin this.

A lookup in the database on every request was rejected, since it gives up what the session cache is for. What remains
is the poll interval, five seconds by default, during which another server still accepts an ended session, and a server
that cannot reach the database does not learn of the end until it can.

A sign-in that is under way while an account's sessions are ended can store its row just after the delete. Disabling an
account and changing its password therefore keep checks of their own at sign-in and rebuild; ending sessions does not
replace them.

### 13. A session is bound to the password it was signed in with

*Added 2026-12-23.*

A company maintains its accounts in the framework's `User` form. Only accounts the company owns are reached, by the
same company condition as every company form and by checks of `UserBusinessObject` that read the stored account.

- **The seed and the session carry a stamp of the password hash.** A sign-in compares it with the stored account once the
  session exists, and a rebuild compares it again, so a reset during a sign-in leaves no session behind. This is the
  check decision 12 asks for, as `OperatorStamp` is for an operator.
- **A password change writes the seed first, naming both passwords.** The account and the session are in different
  databases, so no transaction covers both. In this order the calling session stays valid whether or not the account's
  change succeeds. Two changes at once through one session cannot leave it a stamp that matches neither password: the
  seed is written only over the stamps read before the password was verified, and the change that succeeds removes the
  other one's stamp.
- **A form over `st_user` needs a business object derived from `UserBusinessObject`.** The base form engine refuses to
  write the table for any other, so an application's own account form cannot lose the rules without anyone noticing.
- **An upgraded hash changes the stamp.** The sign-in that upgrades it takes the new stamp. An older session of the
  account goes on while it is cached and signs in again after that.
- **Both password methods accept an encoded payload.** WebAssembly has no session key, and its sign-in already relies on
  HTTPS alone.
- **The `User` model is worth every permission in the company**, since its holder can set an administrator's password. It
  is a model of its own for that reason, like `Role`.
- **One employee per account is checked, not enforced by an index.** An index would refuse existing data, so two saves
  at the same moment can still link one account twice.

For an account granted to other companies of its group, a reset or a change of the password, and a disable by the owner, end
the sessions in the owner company and in every company with a grant, disabled grants included. Disabling or deleting a grant
ends the account's sessions in that company only. Deleting one also removes the account's roles there, so a later grant does
not silently restore them; the employee stays. A grant that the company disabled can be deleted as well, and a later one starts
enabled: the company's decision ends with the grant, and the account comes back without a role.

Failed sign-ins of a granted account count once per company, and once more together over all its grants, so further grants
give nobody further attempts at its password. Sign-ins to the owner company count apart from both: otherwise wrong passwords
sent to one company would show as a lock in the head company and tell a caller which accounts were granted there. This is
part of the default `AuthenticateUser`; a host that replaces it limits the attempts across companies itself.

The head company grants through actions of `UserBusinessObject`, not through a form, because a grant is a row of another
company, which no form writes: `AccountTableGuard` refuses every form over `st_user_access`. The company always comes from the
session, and the actions of the head company return only the names of the other companies and the state of the grant.

*(Revised 2026-12-26: the sessions in the granted companies were to end only when they were rebuilt, which left a disabled
account working there while its session was cached.)*

## Consequences

- Reports and record scope join users inside one database.
- The sign-in contract, the session, the location of the user tables and the user reference columns change together.
  Every UI head, polhem-connector-js and `wire-contracts/` change in the same release.
- Within a session, nothing that depends on the company has to be refreshed or cleared, since the company never
  changes.
- Switching companies costs a sign-in, which ADR-012 avoided. A person working in two companies keeps a session for
  each.
- Account maintenance is new framework work, which decision 13 describes.
- In a group across databases a granted account depends on two databases: it cannot sign in while the head company's is
  unavailable, and other companies cannot create accounts, look accounts up for an employee or open a role that lists a granted
  account then. A company's own accounts go on signing in.
- The filter of decision 3 is new; a mistake in it lets one customer of a shared database see another's accounts, so a
  gate test pins it.

## Why ADR-012's reasons no longer hold

ADR-012 split sign-in from entering a company because the person learns which companies they may enter only after
signing in, because switching would cost a new sign-in, and because "list my companies" needed a phase to run in.
With accounts in company databases, the account cannot be found before the company is known, so the company has to
come first. A person who works in a group knows which company they are about to work in. A company list before sign-in
is refused for the reason in decision 4, and inside a session there is only one company to list. The cost of switching
remains and is accepted.

## Alternatives considered

### Keep users in common and project them into every company database

This needs a sync for every deployment and can go stale everywhere, and it does not let customers manage their own
accounts. Projections remain only for the granted accounts of a group whose companies are in different databases, and are
made from the head company's database, not from common (decision 6).

### Give each company its own account, linked through an external identity

A person with a local password would hold a separate password for each company of the group.

### Store `*` or an empty value in `sys_company_id` for an account of every company

An empty value is the NOT NULL default, so a missed assignment would make an account valid in every company. `*` would
cross into other customers of a shared database, need a special case in every filter, and escape the unique index.

### No tenant level above the company

Up to 2026-12-28 this ADR refused a tenant, because a deployment that holds at most one group already is that boundary. It is
not when one deployment serves several customers and one of them has several companies: either that customer got a
deployment of its own, or its head company would have been everyone's. The level is thin: one table and one column in common. No company table,
session or form carries a tenant, since a session belongs to one company and the company says which tenant it is in.

### Move every user out of common and keep no identity there

Sign-in routing and operator accounts still need common, so common keeps the routing, the identity provider
settings and the deployment-level tables.

### Choose the company after sign-in from a list

This is ADR-012's flow. It needs the account before the company, which is no longer possible, and the list of companies
a person may enter would have to be gathered across company databases.

## Related

- [ADR-012](adr-012-session-company-context.md): the two-phase session this ADR replaces
- [ADR-019](adr-019-permission-authorization-model.md): record scope `Own`, which now joins users in the same database
- [ADR-062](adr-062-row-level-tenancy.md): the company column and filter that `st_user` now gets
