# Deployment Scenarios: Companies, Databases and Accounts

[繁體中文](../../zh-TW/guides/deployment-scenarios.md) · [← Docs Index](../README.md)

> Whether your companies form a group, and whether they share a company database: how to choose, and what to set up

---

## Table of Contents

1. [The Four Scenarios](#1-the-four-scenarios)
2. [Choosing One](#2-choosing-one)
3. [Before You Start](#3-before-you-start)
4. [A Group in One Shared Database](#4-a-group-in-one-shared-database)
5. [A Group with a Database for Each Company](#5-a-group-with-a-database-for-each-company)
6. [A Single Company with Its Own Database](#6-a-single-company-with-its-own-database)
7. [Unrelated Companies Sharing a Database](#7-unrelated-companies-sharing-a-database)

---

## 1. The Four Scenarios

Every account belongs to one company and is stored in that company's database. Two questions decide the rest: do the
companies form a **group**, so that a person of the head company can work in the others with one account, and do they
**share a company database**?

![Four scenarios. In a group with one shared company database, the head company's account and its grants are in that database and let the user into companies a and b. In a group with a database for each company, the account and its grants are in the head company's database, and the databases of a and b hold a copy without a password. A single company with its own database has its own accounts and no grants. Unrelated companies sharing a database each have their own accounts and do not see each other's.](images/deployment-scenarios.svg)

| Scenario | Who signs in to a company | Where the account is |
|----------|---------------------------|----------------------|
| Group, one shared database | Its own accounts, and accounts the head company let in | The shared database |
| Group, a database for each company | Its own accounts, and accounts the head company let in | The owning company's database; other databases hold a copy without a password |
| Single company, its own database | Its own accounts | The company's database |
| Unrelated companies, one shared database | Its own accounts | The shared database, where no company sees another's |

A person signs in with the company id, the user id and the password. A session belongs to one company; to work in
another, the person signs in to that one.

This page covers accounts that sign in with a password kept by Polhem.

## 2. Choosing One

**Whose companies are they?** Every company belongs to a **tenant**, and nothing crosses from one tenant to another. Decide this
first, with the setting `IsMultiTenant`:

| Deployment | `IsMultiTenant` | Tenants |
|------------|-----------------|---------|
| Self-hosted: an organization runs Polhem for its own companies | `false`, the default | One, which you never see |
| Hosted for several customers | `true` | One for each customer |

**Is it a group?** A tenant is a group when it has a head company. In a hosted deployment each customer decides alone: some
tenants are groups, others are not.

Choose a group when people of the head company work in the other companies. When every company only has users of
its own, no group is needed, even if one owner holds them all.

**Shared database, or one each?** Either way a company sees only its own rows, and the definitions are the same.

| | Shared | One for each company |
|---|---|---|
| Separation | By the company id on every row | By database |
| Backup and restore | All companies together | Each company alone |
| Adding a company | No new database | A new database |
| In a group, while the head company's database is down | Nobody can sign in, as it is everyone's database | The other companies' own accounts can sign in, the accounts let in cannot |

The two can be mixed in one deployment, for example with trial customers sharing a database while others have their own.
Which database a company uses is recorded with the company, so it can move later; that means moving its data.

## 3. Before You Start

Each scenario below assumes a host built with `AddPolhemFramework` that runs the
[`db` commands](../database/database-settings-guide.md#7-initializing-a-new-deployment). The company names and ids are
examples. Give each `DatabaseItem` in `DatabaseSettings.xml` whose `CategoryId` is `company` an `Id`; the steps name it with
`--company-database`. The file is described in the
[DatabaseSettings guide](../database/database-settings-guide.md).

`db seed-admin` creates a company, its first user and an administrator role. It asks for the password, or reads it
from `POLHEM_ADMIN_PASSWORD`. Later companies can also be added in the operator console, which manages the
tenants and the head companies as well.

## 4. A Group in One Shared Database

1. Define the databases, with one `DatabaseItem` for the `company` category, here `company`.
2. When the deployment serves several customers, set `IsMultiTenant`:
   [Tenants and Company Groups](../database/database-settings-guide.md#56-tenants-and-company-groups).
3. Create the tables and the companies, and name the head company with `--head-company`:

   ```bash
   dotnet run -- db create
   dotnet run -- db upgrade
   dotnet run -- db seed-admin --company hq --company-database company --head-company
   dotnet run -- db seed-admin --company a --company-database company
   ```

   With `IsMultiTenant`, add the customer's tenant to each, for example `--tenant acme`. It is created when it does not exist.

4. Start the host. Sign in to `hq`, open the `User` form and let accounts into the other company with **Company access**.
5. Sign in to `a` with its own administrator and give those accounts roles on the `Role` form. Until then they can
   sign in but do nothing.

A user id of the head company cannot be let into a company that has the same user id of its own. `db seed-admin` names the
first user `admin` everywhere, so to let the head company's administrator into the others, choose another name for it
with `--user`.

Steps 4 and 5 are described in
[Let the head company's accounts into other companies](../security/permission-authorization.md#let-the-head-companys-accounts-into-other-companies).

[Northwind](../../../apps/Polhem.Northwind/README.md) is this scenario: `northwind` is the head company and `nwasia`
shares its database.

## 5. A Group with a Database for Each Company

The steps are those of [section 4](#4-a-group-in-one-shared-database), with a `DatabaseItem` of the `company` category
for each company:

```bash
dotnet run -- db create
dotnet run -- db upgrade
dotnet run -- db seed-admin --company hq --company-database company_hq --head-company
dotnet run -- db seed-admin --company a --company-database company_a
```

What differs afterwards:

- The framework writes a copy of an account into a company's database when the account is let in, so that the company's
  data can show the person's name. You do not maintain it.
- After moving a company to another database, or restoring one from a backup, run `db rebuild-group-accounts`.
- Keep the head company's database available: accounts it let into other companies cannot sign in without it.

What each database holds, and what to do before moving a company out of a shared database, is in
[Tenants and Company Groups](../database/database-settings-guide.md#56-tenants-and-company-groups).

## 6. A Single Company with Its Own Database

Name no head company; a company is in no group by default.

```bash
dotnet run -- db create
dotnet run -- db upgrade
dotnet run -- db seed-admin --company acme
```

With one `DatabaseItem` in the `company` category, `--company-database` can be omitted. Accounts are added on the `User`
form of the company.

To serve another, unrelated company from the same deployment, set `IsMultiTenant` to `true` first, as
[section 7](#7-unrelated-companies-sharing-a-database) does. Then add a `DatabaseItem`, run `db create` and
`db upgrade`, and then `db seed-admin` with `--company-database` and `--tenant`, or add the tenant and the company in the
operator console. The first company stays in the tenant `default`,
which an operator can rename.

## 7. Unrelated Companies Sharing a Database

Set `IsMultiTenant` to `true`, and give the companies the same `--company-database` and a tenant each:

```bash
dotnet run -- db create
dotnet run -- db upgrade
dotnet run -- db seed-admin --company x --company-database company --tenant x
dotnet run -- db seed-admin --company y --company-database company --tenant y
```

- The tenants keep the customers apart: an account of one can never be let into a company of another. A customer with several
  companies has them in one tenant, which can be a group as in [section 4](#4-a-group-in-one-shared-database).
- Both companies may have a user `admin`: a user id is unique within its company.
- Every table of a `company` form needs the company column, and hand-written SQL must name the company. See
  [Companies Sharing a Company Database](../database/database-settings-guide.md#55-companies-sharing-a-company-database).
- A database that already holds one company's data is ready to share once `db upgrade` has run and every row
  carries that company's id. Run it before the second company is added: with two companies, `db upgrade` cannot tell whose
  the unmarked rows are.

---

## Related Documents

- [DatabaseSettings & DbCategorySettings Guide](../database/database-settings-guide.md): the settings and the `db` commands
- [Permission & Authorization](../security/permission-authorization.md): accounts, roles and access to other companies
- [Tenant Customization](../definitions/customization.md): different labels and arrangements for one company
- [ADR-071](../../../maintainers/adr/adr-071-user-accounts-owned-by-a-company.md) and
  [ADR-062](../../../maintainers/adr/adr-062-row-level-tenancy.md): why accounts belong to a company, and how rows are
  kept apart
