# Permission & Authorization Guide

[繁體中文](../../zh-TW/security/permission-authorization.md) · [← Docs Index](../README.md)

Polhem permissions span **three dimensions**, applied at **two enforcement points** — the **back end** is the authoritative security boundary; the **front end** degrades UI elements as a UX affordance (never a security boundary):

| Dimension | Question | Back end | Front end |
|-----------|----------|----------|-----------|
| **Action** | Can this user perform this *action* on the model? | ✅ authoritative gate — `Can(model, action)` | ✅ toolbar command / button state |
| **Record (row)** | On *which rows* may they do it? | ✅ authoritative scope filter + write re-query | — |
| **Field (column)** | May they *see* / *edit* this sensitive field? | — *(not masked server-side)* | ✅ hide (no `Read`) / lock (no `Update`) |

The **Action** dimension applies at *both* points: the back end enforces it at the method layer (the real boundary), and the front end mirrors it as command/button state so users are not offered actions they cannot perform. **Record** is back-end only. **Field** is front-end only — a UX affordance, not a data boundary (see the caveat in [section 10](#10-enabling-capability-in-a-host-app-opt-in)).

The permission data both back-end dimensions consult — roles, grants, the department tree and the session's identity — comes from in-memory snapshots at request time (the database is read for it only when loading the caches, at sign-in, or when configuration changes). The record-scope checks on writes still query the rows themselves, as described in section 5. Authorization is **orthogonal** to `ApiAccessControlAttribute` (which governs encryption level and whether login is required). See [ADR-019](../../../maintainers/adr/adr-019-permission-authorization-model.md) for the design rationale.

All three dimensions are **company-scoped**. Assets that belong to the installation rather than to any company — API keys, and whatever a deployment adds later — are governed by a separate, parallel decision described in **Part 3**.

---

# Part 1 — Back-end enforcement (Action + Record)

The Action and Record dimensions are the authoritative gate. Both read their permission data from in-memory snapshots and are decoupled from forms.

## 1. Define permission models

A **permission model** is a group of functions that roles are granted together (e.g. `PurchaseOrder`), deliberately distinct from a form's `progId`. Models live in a single registry (`PermissionModels`, `DefineType.PermissionModels`). Each model declares the actions it can grant, each with a default record-scope strategy, and lists the functions that belong to it:

```xml
<PermissionModels>
  <Models>
    <PermissionModel ModelId="PurchaseOrder" DisplayName="Purchase Order">
      <Rules>
        <PermissionRule Action="Read"   Scope="DeptAndSub" />
        <PermissionRule Action="Update" Scope="Own" />
        <PermissionRule Action="Delete" Scope="Own" />
        <PermissionRule Action="Create" Scope="All" />
        <!-- Print / Export omit Scope → inherit the model's Read scope -->
      </Rules>
      <Members>
        <PermissionModelMember ProgId="PO001" />
        <PermissionModelMember ProgId="PO002" />
        <PermissionModelMember ProgId="PO009" />
      </Members>
    </PermissionModel>
  </Models>
</PermissionModels>
```

- `ModelId` is a PascalCase business entity. **One model may hold many functions** (`PO001` create, `PO002` query, `PO009` report are all members of `PurchaseOrder`) — granting once enables all three. A function belongs to one model.
- A model's `Rules` are the actions it can grant. They must cover every action its members offer (section 2).
- The model is bound to neither a table nor a column. Scope strategies are pure semantics; the concrete columns come from the FormSchema (section 2).
- A company can keep its own models in its database (`st_permission_model`, `st_permission_model_rule`, `st_permission_model_member`). A company model replaces the definition model with the same id, and its members are claimed before the definition's, so a company can regroup its functions without a new release.
- A company maintains its models in the framework's `PermissionModel` form (`PermissionModelBusinessObject`): the model, the actions it grants, and the functions it covers. Saving checks that every member is a function `ProgramSettings` registers, that no other model of the company lists it, and that the actions cover what each member offers; it refuses a change to a saved model's id, since grants name the model by it. The new models take effect at once, in this process and, through the cache-notify table, in the others. The form is the only member of its own `PermissionModel` model, so a role needs a grant on that model before anyone can open it.

### Choosing the granularity

A model is the unit a role is granted, so its size decides how finely access can be told apart. The developer chooses it:

- **One model per form** (`ModelId` equal to the form's `ProgId`): each form is granted on its own.
- **One model shared by several forms**: one grant covers them all, and a form added to the model later is covered by the grants that already exist. The forms of one model cannot be granted differently.

When unsure, choose one model per form; a form that no model lists gets one of its own anyway (section 2). Grants are stored by model id in every company's `st_role_grant` (section 3): moving a form to another model changes which grants apply to it at once, while splitting a model or merging two means moving the grants already stored in each company database to the new model ids. Share a model only between forms that present the same business entity and that every role should reach together.

A model does not have to belong to a form: the field sensitivity categories (section 7) are models that no form declares.

## 2. Register a function and mark its scope columns

Every function a deployment serves is registered in `ProgramSettings`, with the actions it offers:

```xml
<ProgramSettings>
  <Items>
    <ProgramItem ProgId="PO001" DisplayName="Purchase Order" Actions="Create Read Update Delete" />
  </Items>
</ProgramSettings>
```

A call to a form business object is allowed only when all three hold:

1. The function offers the action (its `ProgramItem.Actions`).
2. The function's model can grant the action (its `Rules`), and can grant every other action the function offers. A function that offers an action its model lacks is refused entirely, so extend the model, or move the function to a model that has the action.
3. One of the caller's roles holds a grant of the action on the model (section 3).

A function finds its model in this order: a company model that lists it, a definition model that lists it, a model whose id equals its ProgId, and otherwise an **implicit model** whose id is the ProgId. An implicit model can grant whatever its function offers and is granted like any other model. A ProgId that `ProgramSettings` does not register offers nothing, so every call to it is refused, and so is a registered function that declares no `Actions`. At startup a host built with `AddPolhemFramework` logs a warning naming the stored forms that are refused for one of these reasons.

The FormSchema marks which **master-table** columns play the owner / department role:

```xml
<FormSchema ProgId="PO001" ...>
  <Tables>
    <FormTable TableName="PO001" ...>
      <Fields>
        <FormField FieldName="buyer_rowid" Caption="Buyer"      ScopeRole="Owner" />
        <FormField FieldName="dept_rowid"  Caption="Department" ScopeRole="Dept" />
        <!-- ... other fields ... -->
      </Fields>
    </FormTable>
  </Tables>
</FormSchema>
```

Rules:

- `ScopeRole` is **master-table only**. Marking it on a detail table is reported by `PermissionBindingValidator` (see [Definition validation](#definition-validation-host-invoked)) — record scope is decided on the master record; details follow it.
- **A master table may mark multiple `Owner` / `Dept` columns** — each contributes an OR branch. For example a transfer form marks both a from-department (`from_dept`) and a to-department (`to_dept`), so *both* departments' managers can see the record.
- Every form is guarded: there is no form without a model, and no setting that skips the checks.

## 3. Grant roles

Roles, grants and assignments live in each **company database** (`st_` framework tables, per-company config). Several
companies can share one company database, so every row carries the company it belongs to in `sys_company_id`, the company
id in its stored lowercase form; the framework reads only the rows of the session's company:

| Table | Columns | Meaning |
|-------|---------|---------|
| `st_role` | `sys_company_id`, `sys_id`, `sys_name` | a role (a unit you assign) |
| `st_role_grant` | `sys_company_id`, `role_id`, `model_id`, `action`, `scope` | one (role, model, action) the role is granted, plus its record scope |
| `st_user_role` | `sys_company_id`, `user_rowid`, `role_id` | user ↔ role assignment (`user_rowid` is `st_user.sys_rowid`) |

A row written without `sys_company_id` belongs to no company, and the framework does not read it: the grant has no
effect, and no error says so. `db upgrade` later finds such rows. In a database only one company uses, it gives them to
that company, so the grant takes effect from then on; in a database several companies share, it reports them for you to
assign.

`st_role_grant` is **per-action**: the presence of a row is the layer-1 grant; its `scope` (a `ScopeStrategy`) drives layer-2. This is what lets a role *read* its whole department but *update* only its own records.

```sql
-- "Buyer" can read the department-and-sub PurchaseOrders, but only update/delete its own:
INSERT INTO st_role_grant (sys_company_id, role_id, model_id, action, scope) VALUES
  ('acme', 'Buyer', 'PurchaseOrder', 2 /*Read*/,   4 /*DeptAndSub*/),
  ('acme', 'Buyer', 'PurchaseOrder', 4 /*Update*/, 2 /*Own*/),
  ('acme', 'Buyer', 'PurchaseOrder', 8 /*Delete*/, 2 /*Own*/);
-- scope = ScopeStrategy: Inherit=0, All=1, Own=2, Dept=3, DeptAndSub=4
-- action = PermissionActions (flags): Create=1, Read=2, Update=4, Delete=8, Print=16, Export=32

-- Assign the role to a user of the same company. The assignment names the user by row id, since a login id is
-- unique only within the company that owns the account; '<alice's st_user.sys_rowid>' stands for it here.
INSERT INTO st_user_role (sys_company_id, user_rowid, role_id) VALUES ('acme', '<alice''s st_user.sys_rowid>', 'Buyer');
```

`scope = Inherit (0)` defers to the model's per-action default (section 1).

These rows take effect as they are, but the `Role` form lists a role's grants and users by `sys_master_rowid`, the
`sys_rowid` of the role, so set it as well for rows that people maintain in the form. When you write
`sys_rowid` yourself on SQLite, use uppercase with hyphens, as the framework does: it compares row ids as text.
[Tutorial 5](../tutorials/05-permissions.md) has a complete script.

A new deployment starts with one role: `db seed-admin` creates `Administrator` in the company it seeds, assigns it to
the user it seeds, and grants it every action of every model with the `All` scope (see
[Initializing a New Deployment](../database/database-settings-guide.md#7-initializing-a-new-deployment)). Every other
role is yours to create.

A company maintains its roles in the framework's `Role` form (`RoleBusinessObject`) instead of writing these rows by
hand: the role, its grants and its users. The permission model and the user are typed in and checked as they are
entered, and again on save: the model must be one of the company's models and grant the action, a model and action
appear once, and each user must be an account of the company, or one the head company let into it; a disabled account, or one whose access the company disabled, is accepted. The user is typed in by login id and stored by
row id: the form fills the login id in when it reads a role, and refuses one that names no such user. A saved role
keeps its id, since grants and assignments name it. The change takes effect at once, in this process and, through the cache-notify table, in the
others. The form is the only member of its own `Role` model, which `db seed-admin` grants to `Administrator`.

Nothing stops an administrator from removing the grants that let them open the form. Running `db seed-admin` again for
the same user and company gives the `Administrator` role back every grant it lacks.

`st_role_grant` and `st_user_role` also carry `sys_master_rowid`, the row id of their role, which links them to the
form. Rows written without it, by hand or before 1.17.0, are linked by `db upgrade` to the role their `role_id` names
in the same company.

### Maintain the company's accounts

A company maintains its accounts in the framework's `User` form (`UserBusinessObject`). The form lists, reads and saves
only the accounts the signed-in company owns, also when several companies share the database; an account another
company granted to it is not there (see [below](#let-the-head-companys-accounts-into-other-companies)). The server refuses the following whatever the client sends:

- Deleting an account. Clear `enabled` instead: the account cannot sign in, and its sessions in the company end.
- Changing the login id of a saved account, or giving a new one a login id the company already uses.
- Disabling the account one is signed in with.
- Saving or resetting an account of another company, or a copy of an account kept elsewhere (`is_projection`).

The same rules hold for a form of your own over `st_user`: the server refuses its saves and deletes of accounts unless its
business object derives from `UserBusinessObject` and `st_user` is its master table.

The password is not a field of the form. `UserBusinessObject.ResetUserPassword` sets it, for an account in the caller's
record scope, and ends that account's sessions in the company, the caller's own included when it is theirs. An account without a password cannot
sign in. A user changes their own password with `SystemBusinessObject.ChangePassword`, which checks the current one,
keeps the calling session and ends the others. Wrong current passwords count towards a lockout apart from that of the
sign-in. A new password has 8 to 1024 characters.

The Blazor and Avalonia front ends offer both. The list of the `User` form has **Reset password** for a user with
`Update` and no Delete, and saving a new account opens the same dialog; cancelling it keeps the account, which cannot
sign in until it has a password. The shells offer **Change password** in the menu under the user's name, or at the bottom
of the navigation menu on a narrow screen. To give a colleague access, add the account and its password in `User`, add
its login id to a role in `Role`, and pick the account in the colleague's `Employee` record.

> **Grant the `User` model to administrators only.** Whoever holds its `Update` can set an administrator's password and
> sign in as that administrator, so the grant is worth every permission in the company. The form is the only member of
> the model, which `db seed-admin` grants to `Administrator`. Its actions are `Create`, `Read` and `Update`.

A session remembers which password it was signed in with. A sign-in that was under way while the password was reset or
the account disabled leaves no session behind. When a sign-in replaces a weaker stored hash, that session stays, but an
older session of the same account may have to sign in again once its server no longer has it cached.

Saves of the form and password resets are always recorded on the change axis and marked sensitive, whatever the
company's audit rules or `AuditLogOptions.ChangeEnabled` say, unless `AuditLogOptions.Enabled` is off. No entry holds a
password or its hash.

### Let the head company's accounts into other companies

In a [company group](../database/database-settings-guide.md#56-tenants-and-company-groups), the head company decides which other companies of its tenant its accounts may enter. The list of the `User` form has **Company access** there, for
a user with `Update`. It opens a dialog of the companies: ticking one lets the account in, and clearing one, after a question,
deletes the grant, removes the account's roles in that company and ends its sessions there. The employee record stays.
[Deployment Scenarios](../guides/deployment-scenarios.md#1-the-four-scenarios) has a figure of where the accounts and the grants are stored.

Every other company of the group has a **Group accounts** page after the `User` form in the menu, for a user with `Read` on it.
It lists the accounts let in with their roles in that company. A user with `Update` disables or enables an account's access;
disabling ends its sessions there and keeps its roles. The head company sees that the access is disabled and cannot enable it.
Clearing the company and ticking it again makes a new grant, which is enabled; the account comes back without any role, so
it can do nothing there until that company assigns one.
The company cannot let an account in, or change one, but it assigns the roles on its `Role` form and links the account to an
employee on its `Employee` form, whose account lookup lists the accounts let in as well.

The server enforces this in the actions `GetCompanyAccess`, `SetCompanyAccess`, `GetGroupAccounts` and
`SetGroupAccountEnabled` of `UserBusinessObject`, which take the company from the session:

- Only the head company adds or deletes a grant, and only for an account it owns.
- A company's own accounts and the accounts let in cannot share a login id. It is checked when a grant is added and when an
  account is created.
- Disabling an account, and resetting or changing its password, ends its sessions in every company it was let into.
- Without a group the actions are refused, and a grant left in `st_user_access` lets nobody in. Nothing reaches a company of another
  tenant: a grant for one is refused, and lets nobody in when it was written some other way. A disabled head company lets nobody in either.
- The account and its grants are read from the head company's database at sign-in and while the session lasts, never from the copy
  another database holds ([Database Settings §5.6](../database/database-settings-guide.md#56-tenants-and-company-groups)).
- In different databases, an account created in a company and a grant added at the same moment can end up with the same login id.
  The company's own account then signs in, and the one let in does not.
- In different databases the roles are removed after the grant, in a step of its own. When that fails, the head company sees an
  error naming the company; the account is shut out all the same, and the roles are removed before it is let in again.
- No form may write `st_user_access`.

The changes are audited like those of the accounts, in the company that makes them.

## 4. Link users to employees (for department scope)

Department / owner scope needs to resolve **the current user → their department**. A user (`st_user`) is linked to an employee (`st_employee`, company DB) via `st_employee.user_rowid`:

```
st_user.sys_rowid  ──(st_employee.user_rowid)──▶  st_employee  ──(dept_rowid)──▶  st_department
```

At sign-in, the framework resolves `user → employee → department` once and snapshots `UserRowId`, `EmployeeRowId`, `DeptRowId` onto the session. Scope filtering then runs zero-DB. A user without a linked employee gets empty employee/department — `Own` still matches their `UserRowId`, while `Dept`/`DeptAndSub` match nothing (fail-closed).

The `Employee` form links the two with its login account field, which looks accounts up in the `User` form. A save refuses
an account that cannot enter the company (neither owned by it nor let in by the head company with its access enabled), and one already linked to another employee; a link stored before stays. The check
applies to every form over `st_employee`. It reads before it writes and the table has no unique index over the column, so two saves at the same moment can
still link one account twice. The lookup applies the `Read` record scope of the `User` model, so whoever links accounts
needs `Read` on it, but not `Update`.

Because these rows decide scope, the framework's `Department` and `Employee` forms belong to the `Department` and
`Employee` permission models, which ship in its `PermissionModels.xml`; its `ProgramSettings.xml` registers the two
forms. A user who could edit them could move their
own employee row to the top department and widen every `Dept` / `DeptAndSub` scope they hold. Grant `Create`, `Update`
and `Delete` on the two models only to roles that maintain the organization. Grant `Read` to every role that picks a
department or an employee in another form: `GetLookup` is not action-gated, but it applies the `Read` record scope
(section 5), so a role without `Read` finds no candidates. Grant them with scope `All`: neither form marks a department
or owner field, so a `Dept`, `DeptAndSub` or `Own` grant on them admits no row.

A deployment whose `DefinePath` already held its own `ProgramSettings.xml` keeps it: materializing the framework's
defaults does not overwrite a file by default (`MaterializeOptions.Overwrite`). Such a deployment registers
`Department` and `Employee` in it, with the actions they offer, and grants the two models; until then every call to the
two forms is refused, and the host logs a warning at startup naming them.

## 5. How enforcement behaves

### Layer 1 — action gate

`FormBusinessObject` checks `(model, action)` before running:

- `GetList` / `GetData` / `GetNewData` → `Read`
- `Save` → per row by `RowState`: `Added`→`Create`, `Modified`→`Update`, `Deleted`→`Delete`
- `Delete` → `Delete`
- `GetLookup` is **not** action-gated: a user who may not browse the target form still needs to pick a reference value from it. Its exposure is bounded by the form's `LookupFields` and by the record scope below.

Multiple roles **OR-merge** (capabilities accrue). A failing check throws `ForbiddenException`.

### Layer 2 — record scope

**Reads** (`GetList`, `GetData`, `GetLookup`) AND the `Read` scope filter into the query. Out-of-scope rows are filtered out; an out-of-scope single-row fetch returns `null` (indistinguishable from "not found", so a caller cannot probe records they may not see). A business object whose lookup must offer every row, such as a shared unit or currency list, opts out for `GetLookup` by overriding `LookupAppliesRecordScope` to return `false`.

`GetList` also restricts what a caller may name: filter and sort fields must be fields the form's table declares, and a protected column (see section 12) can be neither selected, filtered nor sorted on. A call without paging returns the first page of `PagingOptions.MaxPageSize` rows.

**Writes** are gated by an **authoritative re-query** against the database — `WHERE sys_rowid = id AND <scope>` — *not* by evaluating the submitted payload. A forged DataSet cannot relabel its way past the boundary.

- `Save` checks every existing master row of the payload (any master `RowState` other than `Added`) against the `Update` scope, or the `Delete` scope for a deleted row, on the row id the UPDATE or DELETE statement binds (the row's Original version). A details-only edit leaves the master `Unchanged` but still counts as an `Update`.
- The values an `Added` or `Modified` master row leaves behind must be inside the caller's `Create` or `Update` scope too. The check runs after the `BeforeSave` step, on the row's current values, so owner or department values that a default expression, a `DoBeforeSave` override or a plugin fills in are the ones checked. Without it a user limited to their own records could create a record owned by someone else, or move one of theirs into another department.
- A row whose Original and Current `sys_rowid` differ is refused, and so is a payload that carries detail rows without the master table they belong to.
- Detail rows follow the master: each written detail row must name a master row of the payload, and one the save does not delete when the row is added or modified; a row that names no master is refused. Every modified or deleted detail row must already belong, in the database, to an existing master row of the payload.
- `Delete(rowId)` affects no rows and cascades nothing when the row is out of scope.

A refusal throws `ForbiddenException`.

### Scope strategies

| Strategy | Read filter (and write re-query) |
|----------|----------------------------------|
| `All` | no restriction |
| `Own` | `ownerField IN {UserRowId, EmployeeRowId}` |
| `Dept` | `deptField = DeptRowId` **OR** Own |
| `DeptAndSub` | `deptField IN (department + descendants)` **OR** Own |
| `Inherit` | the model's per-action default (else its Read scope, else `All`) |

- `Dept` / `DeptAndSub` **implicitly include `Own`** — a user always sees records they own.
- **Multiple scope columns**: when the master marks several `Owner` / `Dept` columns, the strategy **OR-unions across all of them** — e.g. a transfer form's `from_dept` and `to_dept` each `IN` the subtree, so a record shows to a manager of either department.
- **Multi-role merge**: if *any* role grants `All` for the action → no filter; otherwise the restrictive strategies are **OR-unioned**.
- The `Own` owner column may hold either a user row id or an employee row id (e.g. the *creator* vs the *employee on a leave form*); the `IN {UserRowId, EmployeeRowId}` set covers both, and a user need not map to an employee.

---

# Part 2 — Front-end capability (Action commands + Field)

The front end degrades UI elements from two **capability snapshots**, one per function and one per model, so users are not offered commands or shown sensitive data they lack permission for. It surfaces **two** of the three dimensions: the **Action** dimension as toolbar command / button state, and the **Field** dimension as sensitive-field hiding / locking. This is **UX only** — the back end (Part 1) remains the authoritative boundary.

## 6. Mark sensitive fields

The Field dimension is **opt-in**: mark only the fields that need controlling. Most fields carry no marker and always render per their layout.

```xml
<FormField FieldName="unit_cost" Caption="Unit Cost" SensitiveCategory="Cost" />
```

`SensitiveCategory` (default `None` = not controlled) is a **named, finite classification** — `Amount`, `Cost`, `PersonalData` — parallel to `ScopeRole`. The designer picks a category rather than inventing an id, so the set is closed and checkable. It applies to **any field**, master or detail grid column.

## 7. Well-known category models

Each non-`None` category maps **by convention** to a permission model whose id equals the category name (`Cost` → the `"Cost"` model). These are ordinary entries in the same `PermissionModels` registry — declare and grant them like any other model. `PermissionBindingValidator` reports an error when a marked category has no matching model (see [Definition validation](#definition-validation-host-invoked)).

```sql
-- A viewer may see cost but not change it (Read only); an editor may change it (Read + Update).
-- Editing requires Read too — Update without Read leaves the field hidden.
INSERT INTO st_role_grant (sys_company_id, role_id, model_id, action, scope) VALUES
  ('acme', 'CostViewer', 'Cost', 2 /*Read*/,   1 /*All*/),
  ('acme', 'CostEditor', 'Cost', 2 /*Read*/,   1 /*All*/),
  ('acme', 'CostEditor', 'Cost', 4 /*Update*/, 1 /*All*/);
```

The category gate is **company-wide and orthogonal to the form's own model**: seeing a `Cost` column depends on `Cost.Read`, *independent* of `PurchaseOrder.Read`. A user may be permitted to read purchase orders yet still have their cost columns hidden. This matches ERP practice — cost/amount/PII visibility is a data-classification concern that should be consistent across every form, granted once.

## 8. How the capability snapshot reaches the client

At sign-in, the back end computes two maps for the session's roles and returns them on the `Login` response, so there is **no extra request**:

- **`LoginResponse.ProgramCapabilities`** — a `Dictionary<progId, PermissionActions>` with the actions each function can actually be used for: what the function offers, that its model can grant, and that the roles hold on the model (`ComposedPermissionModels.GetAllowedByProgId`). This is the decision the back end makes on each call (section 2), so the front end never has to know which model a function belongs to. Only functions with at least one action appear.
- **`LoginResponse.Capabilities`** — a `Dictionary<modelId, PermissionActions>` with the action mask per model (`CompanyRolePermissions.GetAllowedByModel`). The front end reads it for the category models of sensitive fields. Only models the user holds a grant on appear.

## 9. How the client degrades

`ClientInfo.ProgramCapabilities` and `ClientInfo.Capabilities` (`Polhem.UI.ApiBridge`) cache the two snapshots (nullable), and the views read them through `IUserContext.ProgramCapabilities` and `IUserContext.Capabilities`, which `AddPolhemUIApiBridge` registers over `ClientInfo`. `Polhem.UI.Core.Permissions.ElementCapabilityResolver` (a pure, UI-agnostic resolver) evaluates it. The Avalonia views (`FormView`, `ListView`) and the Blazor `FormPage` apply it, the layout half through `LayoutCapabilityApplier`; a view with no `IUserContext` registered sees no snapshot and degrades nothing. A Blazor head keeps the snapshots on `BlazorUserContext` (`Polhem.Web.Blazor`), one per scope, instead of `ClientInfo`: a Blazor Server site serves several users from one process, so the scope is the circuit; a Blazor WebAssembly app has one scope per browser tab.

- **`null` → capability inactive → nothing is degraded.** An app whose sessions have no company, or that does not use permissions, renders exactly as before.
- **Non-null → active.** A function or model absent from its map means *no permission* on it.

Two element kinds consume the resolver:

- **Commands** (toolbar buttons). Each button is tagged at creation with the `PermissionActions` it needs (`New`→`Create`, `Edit`→`Update`, `Save`→`Create|Update`, `Delete`→`Delete`, `View`→`Read`); the resolver's `CanPerform(...)` looks the form's `ProgId` up in the per-function snapshot with **any-of** semantics (`Save` shows if the user holds either `Create` or `Update`). An un-permitted button is hidden. This is the front-end **projection of the Action dimension** as UX.
- **Sensitive fields.** `ResolveField(...)` reads the field's `SensitiveCategory`, looks up the category model, and degrades on **two independent sub-gates** — `Read` controls *visibility*, `Update` controls *editability* — so a field can be viewable but not editable. Applied to master fields and detail grid columns alike.

  | `<category>.Read` | `<category>.Update` | Result |
  |:---:|:---:|---|
  | ✗ | (either) | **Hidden** — the column is not rendered |
  | ✓ | ✗ | **Visible, read-only** — *e.g. see the cost, cannot change it* |
  | ✓ | ✓ | **Visible, editable** |

  Hidden wins over read-only — there is no point marking editability on a field you cannot see.

> **Detail grid actions (add/edit/delete rows) are not capability-gated.** A detail belongs to the same aggregate as its master, so whether its rows can be edited follows the form's edit mode — and the permission to enter that edit mode was already enforced by the toolbar command. Only the grid's sensitive *columns* are degraded.

Degradation never mutates cached definitions: the client applies it to the per-view generated layout, narrowing visibility/editability only.

## 10. Enabling capability in a host app (opt-in)

Capability is **inert until wired**, so existing apps are unaffected. To turn it on:

1. Register the bridge so the views can read the snapshot: `UIServices.Provider = new ServiceCollection().AddPolhemUIApiBridge().BuildServiceProvider();` (see [Development Cookbook § Polhem.UI.* heads](../guides/development-cookbook.md#polhemui-heads-clientinfo)).
2. Declare the well-known category models (`Amount` / `Cost` / `PersonalData`) in `PermissionModels` and grant them (section 7).
3. After `SystemApiConnector.LoginAsync`, hand the response to the client cache:
   ```csharp
   var response = await ClientInfo.SystemApiConnector.LoginAsync(companyId, userId, password);
   ClientInfo.ApplyLoginResult(response);   // caches the company and the capability snapshot, and drops the previous tenant's definitions
   ```
4. On logout, clear it: `ClientInfo.ClearCompanyContext();` (which drops the cached definitions too).

A Blazor host, Server or WebAssembly, replaces steps 1, 3 and 4: `AddPolhemBlazor` registers the scope's
`BlazorUserContext` as its `IUserContext`, so the host records the sign-in on it and signs out through it:

```csharp
@inject BlazorUserContext UserContext
@inject PolhemApiClient Client
@inject ILogger<SignOutPage> Logger

UserContext.ApplyLoginResult(await Client.System.LoginAsync(companyId, userId, password));   // records the company and the capability snapshot for this circuit

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
try
{
    await Client.System.LogoutAsync(timeout.Token);   // ends the session on the server
}
catch (Exception ex)
{
    // An escaped exception would end the circuit; the user is signed out here either way.
    Logger.LogWarning(ex, "Sign-out was not confirmed by the server.");
}
UserContext.SignOut();                                // signs the circuit's client out and clears the snapshot
```

The shell's **Sign out** does both. A client in Local mode runs the call on the caller's thread, where the timeout
cannot interrupt it, so the shell also moves the call to a thread of its own.

> **Caveat — the Field dimension is UX, not a data boundary.** `GetList` / `GetData` still return the sensitive column's value; the client merely hides or locks it. A client that bypasses the standard UI could still receive the raw value over the API. Treat field permission as *presentation*. Anything that must never leave the server belongs behind an **Action** or **Record** boundary (Part 1), or its own permission model — not solely a `SensitiveCategory`. Server-side column masking is a separate future concern (see Non-goals).

---

# Part 3 — Deployment-level administration (outside the company model)

Everything above is scoped to a company: roles, grants and the department tree are **the company's own rows** in its company database (a database of its own, or one it shares, told apart by `sys_company_id`), and `ICompanyAuthorizationService.Can` returns `false` when the session has no company.

Within one request, the company is read from the session once. A business object keeps that read as its `CompanyScope` and hands it to the authorization check, the record scope and its repositories, so all of them act for the same company ([ADR-063](../../../maintainers/adr/adr-063-one-company-scope-per-request.md)). The access-token overloads of these services read the session themselves; call them only from code that has no `CompanyScope`.

Some assets belong to the **installation** rather than to any company — an API key identifies a calling *application*, not a tenant. Guarding those with company permissions would mean one tenant's administrator could act for all of them. They are therefore governed by a separate, parallel decision.

| | Company authorization | Deployment authorization |
|---|---|---|
| Interface | `ICompanyAuthorizationService.Can(companyScope, modelId, action)`; a business object passes its `CompanyScope` | `IDeploymentAuthorizationService.Can(token, action)` |
| Question | May this user do X **inside company C**? | May this caller do X **to the installation**? |
| Identity source | the company's rows of `st_role` / `st_role_grant` / `st_user_role` in its company database | an operator account in common `st_operator`, signed in with `OperatorLogin` (see below) |
| Requires a company | Yes — no company context, no permission | No — by definition there is none |

> **The two never grant each other anything.** Reading or writing a company's records runs the Action and Record gates of Part 1, which consult that company's roles only. A company administrator gains nothing here. Neither check falls back to the other.

An account belongs to a company ([ADR-071](../../../maintainers/adr/adr-071-user-accounts-owned-by-a-company.md)), and an account of a company says nothing about the installation, so no company session holds deployment authorization. It belongs to the **deployment operators**: accounts in the common table `st_operator`, which sign in with `SystemBusinessObject.OperatorLogin` (an id and a password, no company) and never through `Login`. A company account cannot sign in there, and an operator account cannot sign in to a company.

The framework's `DeploymentAuthorizationService` answers `true` only for an unexpired operator session whose account is still enabled and still has the password the session signed in with. It reads the account from a process cache (`OperatorInfo`) rather than the database on each call. Disabling an account or setting its password notifies that cache, so the account's sessions end, and enabling the account again does not bring them back. The running server learns of the change at its next cache-notify poll; the cache also expires after a few minutes, which bounds how long a node that missed the notice still accepts an old session. Several servers therefore need cache-notify turned on, for operators and for every other session that is ended before it expires (see [Session Persistence Constraints](../architecture/development-constraints.md#session-persistence-constraints)). An operator session has no company, so every call that needs one is refused, the same way it is for any session that has not entered a company.

Operator accounts are created, disabled and given a new password only on the host, through the `LocalOnly` methods `AddOperator`, `DisableOperator` and `ResetOperatorPassword`, which the host's `db operator` command calls (see [Initializing a New Deployment](../database/database-settings-guide.md#7-initializing-a-new-deployment)). A new password also enables the account again. The command creates the business object itself, without going through the API, so it needs no session: whoever can run the host is trusted with it. A client that calls them in process, such as a front end that hosts the backend itself, needs a live operator session like any `Authenticated` method: a visitor who has not signed in, a user who has signed out and a company's session are refused, and a remote call is refused whatever it carries. An operator who disables their own account or resets their own password this way loses the session the call was made through. An operator changes their own password remotely with `ChangeOperatorPassword`, which ends their other sessions and keeps the one that made the call. That call needs an encrypted payload, which a client running in the browser (WebAssembly) cannot send, so the server refuses it there, as it does the API key methods. Failed operator sign-ins count towards a lockout of their own, which each process keeps in memory: `db operator reset` runs in a process of its own and does not clear a lockout on the running server, so wait for it to lapse. Also, the audit entries of an operator carry `*` as their company. An operator issues the deployment's first API key as well, as section 11 describes.

### External sign-in of operators

An operator can also sign in through an OpenID Connect provider, such as Microsoft Entra ID. The host adds the
`Polhem.Hosting.ExternalSignIn` package, whose [README](../../../src/Polhem.Hosting.ExternalSignIn/README.md) covers the
setup, and operators maintain the providers while it runs, on the **Sign-in providers** page of the Blazor Server shell's
operator console. The Avalonia shell has no screens for this yet.

- **The server talks to the provider.** The browser comes back to the server, which verifies the identity and hands the
  front end a one-time code; `OperatorExternalLogin` exchanges the code for a session. The provider's tokens and the client
  secret never leave the server.
- **An identity is linked once, with the password.** The first sign-in of an identity gives no session. The operator enters
  the operator id and password of an existing account, which links the two. External sign-in never creates an account, and
  an email address or a name never decides which account an identity belongs to.
- **The password keeps working**, so an unreachable provider locks nobody out.
- **Disabling the account at the provider does not disable it here.** It stops the next external sign-in, but sessions go on
  and the operator's password still signs in. Disable the operator account as well, with `db operator disable`.
- **Changing the password keeps the links; resetting it removes them.** Whoever knew an operator's password may have linked an
  identity of their own, so after a leak check the linked identities, or reset the password on the host with
  `db operator reset`.
- **Unlinking ends the operator's other sessions.** Operators unlink their own identities, on the console's **My account** page; the host removes all of an
  account's with `db operator unlink`.
- **Only the operators' providers are covered.** Accounts of a company sign in with `Login` as before.

## 11. What deployment authorization covers

`DeploymentAction` is a deliberately small enumeration; it lists only the actions the framework performs:

| Action | Gated operations |
|--------|------------------|
| `ManageApiKey` | `SystemBusinessObject.CreateApiKey`, `ListApiKeys`, `SetApiKeyEnabled`, `SetApiKeyExpiry` — issuing, listing, enabling or disabling, and expiring API keys |
| `ReadDbAnomalyLog` | `AuditLogBusinessObject.GetDbAnomalyLog` — the database anomaly log (`st_log_anomaly_db`), which carries no company and records every tenant's database ids and SQL command templates |
| `ReadCrossCompanyLog` | `AuditLogBusinessObject.GetCrossCompanyLoginLog`, `GetCrossCompanyApiAnomalyLog`, `GetAuditCompanies` — the sign-in log and the API anomaly log of every company, and the list of companies to filter them by. The change and access logs hold a company's own data and have no such query, so an operator cannot read them. An API anomaly includes the message of the exception, which can quote a value from the call that failed |
| `ManageOperator` | `SystemBusinessObject.AddOperator`, `DisableOperator`, `ResetOperatorPassword` — creating, disabling and resetting operator accounts, in process only |
| `ManageCompany` | `SystemBusinessObject.ListCompanies`, `AddCompany`, `RenameCompany`, `SetCompanyEnabled`, `ListTenants`, `AddTenant`, `RenameTenant`, `SetTenantHeadCompany`, `SetCompanyTenant` — listing the companies, adding one with its first administrator, renaming, and enabling or disabling; and managing the [tenants](../database/database-settings-guide.md#56-tenants-and-company-groups), their head companies and which tenant a company belongs to. Disabling a company refuses its sign-in and ends all of its sessions. These methods accept only an operator's session, also when the host replaces `IDeploymentAuthorizationService` |
| `ManageIdentityProvider` | `SystemBusinessObject.ListIdentityProviders`, `SaveIdentityProvider`, `SetIdentityProviderEnabled`, `TestIdentityProvider` — the external identity providers the operators sign in with. These methods accept only an operator's session, also when the host replaces `IDeploymentAuthorizationService` |
| `ManageDefinition` | `SystemBusinessObject.SaveDefine`, `GetCustomizePluginSettings`, `SaveCustomizePluginSettings`, and `GetDefine` for the types no client is served, such as the server settings and the permission models — in process only, except that `GetDefine` serves the types a client renders from to every signed-in caller |
| `ManageDatabase` | the system functions `UpgradeTableSchema` and `TestConnection` of `SystemBusinessObject.ExecFunc` — in process only |

All of these methods need a live access token, in process as over HTTP: whether a method needs a session and whether the call is local are separate questions, and a local call skips only the protection level ([ADR-071](../../../maintainers/adr/adr-071-user-accounts-owned-by-a-company.md), decision 11). A new deployment therefore creates its first operator on the host with `db operator add`, and that operator signs in and issues the first API key. The API key methods run the check for every client, so neither a company's session nor a disabled operator manages keys from a front end that hosts the backend itself. Host code that creates a business object itself (`IBusinessObjectFactory`) with no access token is not a client: it does not pass through the API and is trusted, which is how the `db operator` command works. The methods of `ManageOperator`, `ManageDefinition` and `ManageDatabase` follow the same rule in process, and additionally accept only an operator's session when the host replaces `IDeploymentAuthorizationService`. A company's session still reads the definitions a client renders from. A `LocalOnly` function of an application's own is checked only for being called in process: whether it reaches beyond the caller's company is for the application to decide. The two audit actions run the check for every caller, host code included.

## 12. Protected columns of `st_user`

`st_user.password` is kept away from the FormSchema-driven data path at runtime, not by convention: `ProtectedFields` lists it, and the write path (`DataFormRepository.Save`) strips it from every INSERT and UPDATE **even if a form declares it**. The column grants the privilege of *being* the user, and its contents are load-bearing — `PasswordHasher.VerifyPassword` parses the iteration count, salt and hash out of the stored string, so a form writing that column would be storing values the verifier never produced. Reads are guarded too, because a column that can be filtered or sorted on can be read one comparison at a time: a query that names a protected column in its select list, filter or sort is refused, and a query that asks for every field leaves it out. The framework itself writes the column only to replace a weaker stored hash after a successful sign-in, and in `ResetUserPassword` and `ChangePassword` (section 3). `ProtectedFields` also lists `st_user.is_projection`, which marks a copy of an account kept elsewhere, and guards `st_operator.password` the same way; only the operator methods described at the start of Part 3 write it.

> **Upgrading:** a deployment that set passwords through its own maintenance form over `st_user` will find that column silently dropped from the save. Use the reset password command of the `User` form instead; a form has no way to produce a value `VerifyPassword` will accept.

The framework ships no `st_user` rows. A brand-new deployment gets its first user from the host's `db seed-admin` command (see [Initializing a New Deployment](../database/database-settings-guide.md#7-initializing-a-new-deployment)), which creates that user in the company it names and gives it the `Administrator` role of section 3 unless `--no-admin-role` is given. It never changes an existing user, and it writes no audit entry, because it runs without a session.

## 13. Audit trail

Deployment operations are recorded on the change axis (`st_log_change`) under the `System` prog id, with `source` naming the operation (for example `System.CreateApiKey`, `System.SetApiKeyEnabled`, `System.SetApiKeyExpiry`) and the acting user denormalised into `user_id` / `user_name` as with any other audit row. The `changes_xml` payload carries before/after values, so the trail distinguishes enabling a key from disabling it — both are an `Update` and would otherwise be indistinguishable. Changes to operator accounts are recorded the same way; those made with `db operator` name the account but no acting user, because the command runs without a session.

Two properties are worth knowing:

- **Always marked sensitive** (`is_sensitive`), so a log filtered down to what matters still shows them.
- **Not subject to `AuditLogOptions.ChangeEnabled`.** That switch exists so a deployment can opt out of the volume of ordinary business-data history; managing the installation's keys is neither ordinary nor voluminous. Turning it off leaves these entries in place — only turning off `AuditLogOptions.Enabled` entirely stops them.

An API key audit entry records the key's id, name, type, contact and expiry. It **never** records the secret or its hash: the log database is a separate store with its own, usually wider, readership.

---

## Definition validation (host-invoked)

`PermissionBindingValidator.Validate(schemas, models)` checks the permission markings on form fields
against the permission registry: `ScopeRole` is marked on master tables only, and every non-`None`
`SensitiveCategory` has a matching well-known model. It returns one message per violation and an
empty list when the definitions are valid.

**The framework does not call it for you.** Neither mistake stops the application from starting; each
surfaces later as a permission check that behaves differently from what was intended. A `ScopeRole`
on a detail table, for one, is ignored, so that table carries no record scope of its own. Invoke the validator yourself where a failure is
cheap to act on: at host startup, in a deployment smoke test, or in a CI step over the definitions
in your `DefinePath`.

What the framework does check at startup is whether each stored form can be served at all: a host built with
`AddPolhemFramework` logs a warning listing the forms that `ProgramSettings` does not register, that declare no
`Actions`, or that offer an action their model cannot grant, because every call to such a form is refused. The models
are composed from the definitions alone, so a company's own models are not considered. The warning never stops the
host.

The build reports the same mistakes in the definition files earlier, through the analyzer rules
[POLHEM1009 and POLHEM2009 to POLHEM2011](../reference/analyzer-rules.md): a FormSchema that still carries
`PermissionModelId`, a model member that `ProgramSettings.xml` does not register, a ProgId listed by two models, and a
function whose model does not cover its `Actions`.

```csharp
var errors = PermissionBindingValidator.Validate(allFormSchemas, permissionModels);
if (errors.Count > 0)
    throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
```

## Caching & invalidation

- Role/grant/user-role tables and the company's permission models load into a per-company `CompanyRolePermissions` cache; the department tree into a per-company `DepartmentTree` cache. Both are DB-sourced and evicted via the common cache-notify poller.
- `SessionInfo.CompanyScope` (a `SessionCompanyScope`) holds the request-time snapshot (`Roles`, `UserRowId`, `EmployeeRowId`, `DeptRowId`), populated at sign-in, removed with the session at `Logout`. A session never changes company, so a check never sees roles from one company and row ids from another.
- The client capability snapshots (`ClientInfo.ProgramCapabilities`, `ClientInfo.Capabilities`) are also point-in-time: populated at sign-in, cleared on logout / token change. Sign in again to refresh it after a grant change.
- Snapshots are point-in-time: configuration changed mid-session is reflected for cache-backed checks (`Can` reads the live cache) but role/employee/department snapshots on an existing session update on the next sign-in.

## Transport & credential hardening (production)

- **Require HTTPS.** `Login` is declared `ApiProtectionLevel.Public`: `SystemApiConnector.LoginAsync` sends the password as `PayloadFormat.Encoded` (serialize + compress + Base64 — *not* encryption), and a JavaScript client may send it as Plain. `ChangePassword` and `ResetUserPassword` accept an encoded payload as well, for the WebAssembly client: every other .NET client encrypts them, but the server does not insist on it. The RSA handshake only protects the session key the server returns, and a browser (WebAssembly) client skips it. Transport confidentiality therefore rests entirely on TLS. Serve every production endpoint over HTTPS (and enable HSTS); never expose the JSON-RPC endpoint over plain HTTP.
- **Issue an API key.** Until `st_api_key` holds an enabled key, the default `ApiAuthorizationValidator` accepts any non-empty `X-Api-Key`; once one exists, only issued, enabled, unexpired keys pass. A host that calls `AddPolhemApiKeyGateCheck` logs the missing gate at startup, as an error outside the Development environment. The API key identifies the calling application; user authentication runs on the Bearer access token either way. See [API Key Management](api-key-management.md). A host that needs a different transport check registers its own `IApiAuthorizationValidator` in the service collection.

## Non-goals

- **Declarative custom-command model** — standard toolbar commands are tagged in code (section 9); Print / Export / Approve as *data-defined* `FormLayout` elements are not modelled yet. When added, custom commands will carry their own opt-in `PermissionActions`.
- **Back-end field masking** — the Field dimension is front-end UX. Server-side masking of sensitive columns (so their values never leave the server) is not yet implemented; use an Action/Record boundary for hard data confidentiality today.
