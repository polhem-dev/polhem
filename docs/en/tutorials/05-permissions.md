# Permissions: a Clerk and a Read-Only Account

[繁體中文](../../zh-TW/tutorials/05-permissions.md)

About 30 minutes · Complete code: [`samples/Tutorial/Step05`](../../../samples/Tutorial/Step05/)

> Give the application two more users: a clerk who enters orders but only reads the master data, and a viewer who
> may only read. The forms are grouped into permission models, each user gets a role, and the screens offer each user
> only the commands their role allows.

You continue with the project of [chapter 4](04-rules-and-business-object.md). To start here instead, copy
`samples/Tutorial/Step04`, then run its `db upgrade` and `db seed-admin` commands as [chapter 1](01-backend-and-first-form.md) describes.

You need the `sqlite3` command for section 3. macOS and most Linux distributions have it; on Windows, download the
command-line tools from <https://sqlite.org/download.html>.

## How permissions work

Every call on a form is checked against three things:

| Where | Says |
|-------|------|
| `ProgramSettings.xml` | Which actions the form offers (`Actions`, chapter 1) |
| `PermissionModels.xml` | Which permission model the form belongs to, and which actions the model can grant |
| The role tables of the company database | Which actions each role holds on each model, and which users have the role |

A call goes through only when the form offers the action and one of the caller's roles holds it on the form's model.
Until now every form was its own model, named after the form, and `admin` held everything through the
`Administrator` role. A permission model lets you grant a group of forms at once.

## 1. Group the forms into models

The first run wrote `Define/PermissionModels.xml` with the models of the framework's own forms. Add two models to its
`Models`, one for the master data and one for the orders:

[Define/PermissionModels.xml](../../../samples/Tutorial/Step05/Define/PermissionModels.xml#models "snippet")

- `Members` lists the forms of the model, by their name in `ProgramSettings.xml`. A form belongs to one model.
- `Rules` lists the actions the model can grant. They must cover the `Actions` of every member; a form that offers an
  action its model cannot grant is refused, and the site warns about it when it starts.

The forms have moved to new models, so `admin` needs grants on them. Run the seed again:

```bash
dotnet run -- db seed-admin --company northwind
```

It adds the `Administrator` role's grants on `MasterData` and `Sales`. The grants on the old per-form models stay, but
no form uses them any more.

## 2. Add the users

`db seed-admin` also creates other users. Keep them out of the administrator role:

```bash
dotnet run -- db seed-admin --company northwind --user clerk --name Clerk --no-admin-role
dotnet run -- db seed-admin --company northwind --user viewer --name Viewer --no-admin-role
```

Each command creates the user in the company `northwind`, with the password it asks for. `--no-admin-role` keeps the
user out of the `Administrator` role. They can sign in, but hold no role yet, so every form refuses them.

## 3. Give them roles

Roles live in three tables of the company database: `st_role` names a role, `st_role_grant` lists what the role holds
on each model, and `st_user_role` gives users their roles. The framework's `Role` form maintains them: a role, its
grants and its users on one screen. This chapter writes them with SQL instead, so that you can script the setup and repeat
it in chapter 8. Create `roles.sql` in the project folder:

[roles.sql](../../../samples/Tutorial/Step05/roles.sql#roles "snippet")

[roles.sql](../../../samples/Tutorial/Step05/roles.sql#grants "snippet")

[roles.sql](../../../samples/Tutorial/Step05/roles.sql#assignments "snippet")

- Every row names its company in `sys_company_id`. A row without it belongs to no company and is ignored.
- `sys_rowid` identifies a row. The script writes it in uppercase with hyphens, as the framework does: SQLite compares row ids
  as text, and the `Role` form could not open a role whose id is written another way.
- `sys_master_rowid` holds the row id of the role. It is what puts the grants and the users under their role in the form.
- A user role names the account by its row id, `st_user.sys_rowid`, so the assignment reads it from `st_user`.
- A grant is one action on one model. The clerk reads the master data, and creates, reads and updates orders; the
  viewer reads both. Nobody but `admin` deletes.
- `scope` says which records the action reaches. `1` is every record of the company; the
  [permission guide](../security/permission-authorization.md#scope-strategies) describes the others, such as a user's
  own records or their department's.

The site keeps each company's roles in memory, so run the script while it is stopped, then start it:

```bash
sqlite3 northwind.db < roles.sql
dotnet run
```

To see the result in the form, open <http://localhost:5180/form/Role> and sign in as `admin`. From there on you can change
the roles in the form, and a change takes effect without a restart. To offer it in the menu, add a `MenuEntry` with
`ProgId="Role"` to `Define/MenuSettings.xml`.

## 4. Try it

Sign in as `viewer`. Every form opens, but its list offers only **View** and **Query**: the screens leave out the
commands the role cannot use. Sign out and sign in as `clerk`. The master data is still read-only, and **Orders**
offers **New** and **Edit** but not **Delete**.

Hiding a button is only a convenience; the backend is what refuses. Call it directly as the viewer:

[call-api.sh](../../../samples/Tutorial/Step05/call-api.sh#calls "snippet")

```bash
POLHEM_USER_PASSWORD='<the viewer password>' ./call-api.sh viewer
```

The list comes back, and the delete is refused with the error code `-32004` and a message that names the model and the
action. Run it as `admin` and the delete goes through, and removes nothing, because no category has that id.

## What you have

Three users with three roles, two permission models that group the forms, and screens that offer each user what
their role allows. The rules are in definitions and in the database, not in code.

The next chapter translates the screens and lets one company rename what it sees, without touching the others.
