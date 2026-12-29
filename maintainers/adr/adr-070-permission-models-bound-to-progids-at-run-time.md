# ADR-070: Functions join permission models at run time, the way users join roles

## Status

**Accepted (2026-12-18)**

Partially supersedes [ADR-019](adr-019-permission-authorization-model.md): the binding of a form to its permission model
through `FormSchema.PermissionModelId`, fixed at development time, and the rule that a form with no model is not
checked. The two-layer enforcement, the record scope and `st_role_grant` stay as ADR-019 describes them.

## Context

ADR-019 grants permissions to a business entity, the permission model, rather than to a form, so that several forms of
one entity share one grant. The two sides of a grant are configured in different ways:

| | User side | Function side |
|---|---|---|
| Individual | user (`st_user`) | function (ProgId) |
| Group | role (`st_role`) | permission model |
| Membership | role member (`st_user_role`), set at run time in each company | `FormSchema.PermissionModelId`, set by the developer |
| Joined by | `st_role_grant` (role, model, action, scope) | |

Who belongs to which role is data that the people running the system change. Which function belongs to which model is
part of the definitions, so the size of each model is decided once by the developer. The user guide's section on
choosing the granularity (`docs/en/security/permission-authorization.md`) states the cost: grants are stored by model id
in every company database, so splitting a model later, or merging two, means moving the stored grants of every company.
The people who know how a company wants its functions grouped are its consultants and its IT staff, not the developer
of the application, and they cannot change a definition the application ships.

A form whose FormSchema names no model is not checked at all: every authenticated user of the company may read and
write through it. POLHEM1008 and a startup warning (`UnguardedFormWarningService`) report such forms, but nothing
refuses them.

## Decision

### 1. A permission model is a group of functions, and its members are run-time data

The function side mirrors the user side. A permission model groups functions as a role groups users, and which
function belongs to which model is stored in each company database, next to `st_role_grant`, where the people
administering the company can change it. The grants themselves keep their shape: one row per (role, model, action)
with its scope.

Membership is per company because grants are per company. A deployment-wide grouping with per-company grants would let
one model id mean different sets of functions to the grants that refer to it.

### 2. A function belongs to exactly one model

A ProgId is a member of at most one model, so the membership table is keyed by ProgId, a check looks up one model, and
an administrator can read who controls a function from one row. Allowing several models would make the effective
permission of a function the union of grants on models that each look complete on their own.

### 3. A function that no model claims is its own model

Every ProgId has an implicit model whose id is the ProgId itself. It needs no stored row, and it is checked like any
other model: without a grant, every action is refused. One model per function is therefore the default granularity,
which is what the user guide already recommends when in doubt, and grouping only merges.

A configured model may use the id of a ProgId only when that ProgId is one of its members. Turning a function's implicit
model into a group by adding members to it therefore keeps the grants already given to that function.

### 4. The developer's defaults are members in `PermissionModels`

`PermissionModel` gains a member list. The `PermissionModels` definition keeps the models the developer ships, and now
also their default members. `FormSchema.PermissionModelId` is removed: a definition that still carries the attribute
loads without it, and its form falls to the model the member lists give it. A ProgId's model is the first of:

1. its membership in the company database;
2. its membership in the `PermissionModels` definition;
3. its implicit model.

> Revised 2026-12-18, before 1.17.0 shipped: the first version of this decision kept `PermissionModelId` as an obsolete
> third step, read as a fallback while definitions moved to member lists. Every definition in the repository had moved
> by then, and the fallback made a form's model depend on a file the composition otherwise never reads, so it was
> removed in the same release rather than one later.

Keeping the defaults in `PermissionModels` lets the run-time models be composed from `ProgramSettings` and
`PermissionModels` alone, without loading every FormSchema.

A model that no function belongs to stays valid. The field sensitivity categories (`SensitiveCategory`) are such
models, defined by the framework, and this decision does not change them.

### 5. Each company runs on one composed `PermissionModels`

For each company, the backend composes a complete `PermissionModels` from the models and members of the definition, the
models and members of the company database, and one implicit model for every ProgId in `ProgramSettings` that neither
claims. A company model replaces a definition model with the same id. After composition every ProgId in
`ProgramSettings` belongs to exactly one model, so the "no model, skip the check" path of ADR-019 is removed. A ProgId
that is not in `ProgramSettings` is treated as its own model, with the same result as an implicit model.

The composed instance is new: it never mutates the cached `PermissionModels` definition, which the rule on cached
objects forbids (`docs/en/architecture/development-constraints.md`). It is kept in the company's cache, so a check still
reads no database, and it is rebuilt when either source changes: `ProgramSettings` or `PermissionModels` through
`IDefineAccess`, or the company's tables through cache-notify. The record-scope resolution (`IScopeResolver`, including
`Inherit`) and `PermissionBindingValidator` read the composed models.

### 6. A model and a function each declare their actions

- **A model's actions are what can be granted.** The grant screens offer only these, and `st_role_grant` holds only
  these.
- **A function's actions are what it offers**, declared on its `ProgramItem` in `ProgramSettings`. They are a fact about
  the code: a report offers no Delete.
- **A call is allowed only when both hold:** the ProgId offers the action, and one of the user's roles is granted that
  action on the ProgId's model. A function that does not offer an action refuses it whatever the grants say.
- **A function joins a model only if the model has all of its actions.** Otherwise the membership is refused, and the
  model is extended first, so that every action a function offers can be granted.
- **An implicit model's actions are its function's actions.**

For example, a model with actions a, b, c and d has the members 01 (a, b), 02 (c) and 03 (c, d). A grant of (model, c)
applies to 02 and 03 together, and a grant of (model, d) to 03 alone. To grant c on 02 and 03 separately, one of them
moves to another model.

Actions stay the fixed `PermissionActions` enum, so `st_role_grant.action` keeps its type. Custom business actions,
such as Approve, are not part of this decision.

### 7. The client receives resolved capabilities, not the grouping

Today `IEnterCompanyResponse.Capabilities` maps a model id to the granted actions, and the client finds a form's model
through its FormSchema. Under decision 1 that binding is company data that the client does not have. The backend
resolves the capabilities through the composed models and sends them keyed by ProgId; the sensitivity-category models,
which no function belongs to, stay keyed by model id. The client never needs the membership table.

> Implemented in 1.17.0: the ProgId capabilities are `ILoginResponse.ProgramCapabilities`, next to `Capabilities` keyed
> by model id. `IEnterCompanyResponse`, which "today" above refers to, went with `EnterCompany`
> ([ADR-071](adr-071-user-accounts-owned-by-a-company.md)).

### 8. Unguarded forms become refused, in a minor version, with no switch

A form whose FormSchema names no model is open to every authenticated user today. Under decision 3 it is refused until a
role is granted its implicit model. There is no option to keep the old behavior: an option would keep the unguarded path
that this decision removes, and the default would be the unsafe one.

This breaks the behavior of applications that rely on unguarded forms. [ADR-052](adr-052-breaking-changes-in-1-x-minors.md)
allows that in a 1.x minor version; the release notes give the migration step (grant the implicit models, or move the
forms into models, before upgrading), and Northwind and the samples ship the grants they need in the same change.
POLHEM1008 no longer reports a form without `PermissionModelId`, and the startup warning about
unguarded forms is removed with the path it reported.

## Consequences

- Consultants and IT staff can regroup functions in a running system without a new release, and the developer no longer
  has to choose the final granularity up front.
- Every registered function is guarded. Forgetting to bind a form no longer opens it to every user; it closes it until
  someone grants it.
- Moving a function to another model changes which grants apply to it at once. Grants left on its previous model stay
  stored and apply to that model's remaining members. Whether the administration screens warn about this, or offer to
  move them, is decided with those screens.
- Two definitions now describe a function's actions: the `ProgramItem` declares them, and the business object
  implements them. Nothing ties the two together yet.
- Whether a company model stores a default scope per action, or `Inherit` keeps falling back from the model's default to
  its Read default to `All` as it does today, is decided when the tables are designed.
- The capability snapshot changes shape (decision 7); this is a change of the `Polhem.Api.Contracts` surface and of the
  wire, made under ADR-052 together with the client.

## Alternatives considered

### Keep the binding in FormSchema and let a customization override it

The customization layer can already override a definition per deployment. It would let a deployment regroup functions
without code, but not a company, and it would still be a definition edited by whoever deploys the application, not data
the company's administrators change. Grants are per company, so the grouping belongs there too.

### Grant actions to ProgIds directly, with no models

Granting each function on its own removes the grouping problem altogether, but it also removes what a model gives: one
grant that covers every function of an entity, including functions added later. Decision 3 keeps the per-function
granularity as the default without giving that up.

### Let a function belong to several models

Rejected under decision 2: the effective permission of a function would be the union of several models' grants, which
nobody can read from any one of them.

### Make the implicit model opt-in

Rejected under decision 8: the option would keep an unguarded path, and an application that never turns it on would keep
it forever.

## References

- [ADR-019 (permission authorization model)](adr-019-permission-authorization-model.md)
- [ADR-052 (breaking changes in 1.x minor versions)](adr-052-breaking-changes-in-1-x-minors.md)
- [ADR-017 (DB cache invalidation)](adr-017-db-cache-invalidation.md)
- User guide: [en/security/permission-authorization.md](../../docs/en/security/permission-authorization.md)
- Issue: [#682](https://github.com/polhem-dev/polhem/issues/682)
