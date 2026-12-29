# FormSchema-Driven Database Access

[繁體中文](../../zh-TW/definitions/formschema-data-access.md) · [← Docs Index](../README.md)

> How Polhem.Db turns a `FormSchema` into SQL at runtime

---

## Table of Contents

1. [What It Does](#1-what-it-does)
2. [Why It's Not an ORM](#2-why-its-not-an-orm)
3. [Core Concepts](#3-core-concepts)
4. [Examples](#4-examples)
5. [Implementation Mapping](#5-implementation-mapping)
6. [When to Use / Not Use](#6-when-to-use--not-use)
7. [Limitations and Design Tradeoffs](#7-limitations-and-design-tradeoffs)
8. [Further Reading](#8-further-reading)

---

## 1. What It Does

Polhem.Db uses `FormSchema` as the unit for describing business entities, links `FormSchema` instances through foreign-key fields (`RelationProgId`) into relation chains, and dynamically composes SELECT / INSERT / UPDATE / DELETE statements at runtime, returning data through `DataSet` — **without depending on strongly-typed entity classes**.

This is **not a subset or variant of ORM**, but a parallel approach alongside it.

---

## 2. Why It's Not an ORM

ORM (Object-Relational Mapping) addresses the impedance mismatch between **OOP object models** and the relational model. Polhem.Db addresses the mapping between **business form models** and the relational model. Different mapping endpoints lead to different design tradeoffs.

### 2.1 Key Differences

| Aspect | ORM | FormSchema-driven access |
|---|---|---|
| Mapping target | **Objects** (compile-time classes) | **Definitions** (runtime `FormSchema`) |
| Carrier | typed object graph | `DataSet` / `DataTable` |
| Model form | C# class + attributes | `FormSchema` object (cached at runtime; persisted via XML or other formats) |
| Relation level | Table-level | Form-level |
| Change cycle | edit class → recompile → redeploy | edit definition → reload cache → effective immediately |
| Query interface | LINQ + Expression Tree | `FilterNode` + field name string |
| Materialization | auto-hydrate to entity instances | no instantiation; rows in `DataRow` |
| Change tracking | Identity Map / Change Tracking (per entity property) | `DataRow.RowState` + `DataSet.GetChanges()` (per-row state machine built into DataSet) |

### 2.2 Why This Approach

The high churn of enterprise information systems makes compile-time binding (ORM) costly:

- **Dynamic fields**: fields appear or hide based on role / permission / company; strongly-typed classes need extensive conditional branching.
- **Customization**: the same form may carry different fields in the deployments of different customers; class variants explode.
- **Multi-tenancy**: the tenants of one deployment share a `FormSchema`, but each may have its own `FormLayout` that shows different fields of it; compile-time binding cannot scale.
- **Dynamic relation sources**: the same form may reference different sources in different scenarios (e.g., a quotation form linking different customer sources across workflows).

Polhem.Db pushes these "moving" parts out to reloadable runtime `FormSchema` definitions, removing recompilation as a routine cost.

---

## 3. Core Concepts

### 3.1 Form-Level Relations

Here a relation is **not** "this table's FK points to that table's PK", but rather "this **form** references another **form**".

The declaration lives in `FormField.RelationProgId`. At runtime `FormSchema` is an **in-memory cached object**; XML is one of its common persistence formats (and in principle it could be loaded from a database, JSON, or other sources). The XML form is shown below for readability:

```xml
<FormField FieldName="pm_rowid" RelationProgId="Employee">
  <RelationFieldMappings>
    <FieldMapping SourceField="sys_name" DestinationField="ref_pm_name"/>
  </RelationFieldMappings>
</FormField>
```

`RelationProgId="Employee"` points to another `FormSchema`, **not** to a table. This abstraction makes "form" the unit of business entity, not raw tables.

### 3.2 Single-hop Declaration, Multi-hop Execution

**Each `FormSchema` only declares its direct (one-level-down) references.** Multi-level JOINs are resolved at runtime by recursively walking the `FormSchema` chain.

```
Project    declares:  pm_rowid    → Employee
Employee   declares:  dept_rowid  → Department

When a developer writes  Project → ref_pm_dept_name :
Runtime expands to:      Project → Employee → Department  (two-level JOIN)
```

The cognitive load on developers stays at single-hop (each `FormSchema` only looks one level down), while the resulting SQL can be arbitrarily deep.

### 3.3 Place in Definition-Driven Architecture

```
Definition-Driven Architecture (overall architecture)
└── FormSchema (Single Source of Truth)
    ├── drives UI         → FormLayout
    ├── drives DB         → TableSchema
    ├── drives validation → Rules (FormRule)
    └── drives data access → SQL generation (this document)
```

Runtime SQL generation is the data-access manifestation of DDA, sitting alongside `FormLayout` and `TableSchema` as the three projection facets of `FormSchema`.

### 3.4 Lookup-only Mappings

The same `RelationFieldMappings` also tell the UI what to write back when the user picks a row in the lookup window: the picked row's `sys_rowid` goes into the foreign-key field, and every mapping's source value goes into its destination. Sometimes a selection should carry more along than the join reads. On a leave request that stores both the employee and the department, picking an employee should also fill the request's own department:

```xml
<FormField FieldName="emp_rowid" RelationProgId="Employee">
  <RelationFieldMappings>
    <FieldMapping SourceField="sys_id"        DestinationField="ref_emp_id" />
    <FieldMapping SourceField="sys_name"      DestinationField="ref_emp_name" />
    <FieldMapping SourceField="dept_rowid"    DestinationField="dept_rowid"    LookupOnly="true" />
    <FieldMapping SourceField="ref_dept_id"   DestinationField="ref_dept_id"   LookupOnly="true" />
    <FieldMapping SourceField="ref_dept_name" DestinationField="ref_dept_name" LookupOnly="true" />
  </RelationFieldMappings>
</FormField>
<FormField FieldName="dept_rowid" RelationProgId="Department">
  <RelationFieldMappings>
    <FieldMapping SourceField="sys_id"   DestinationField="ref_dept_id" />
    <FieldMapping SourceField="sys_name" DestinationField="ref_dept_name" />
  </RelationFieldMappings>
</FormField>
```

A mapping marked `LookupOnly="true"` is written back on a lookup selection but **takes no part in SQL generation**:

- `dept_rowid` is a stored column of the leave request. If the employee relation joined it, `WHERE` and `ORDER BY` on `dept_rowid` would read the employee's *current* department instead of the one saved on the request.
- `ref_dept_id` / `ref_dept_name` are filled by the join through `dept_rowid`. The lookup-only copies only keep the screen in step until the row is saved and reloaded.

Two requirements:

- The source fields must be listed in the target form's `LookupFields`, because the lookup query returns only those. A missing one is reported when the selection is applied, unless the foreign key calls back the server (§3.5).
- A relation field (`Type="RelationField"`) filled only by lookup-only mappings is empty after every reload. Analyzer POLHEM1006 reports it; add a regular mapping on the foreign key the value comes from.

### 3.5 Filling the Row from the Server on Change

A lookup window shows a few columns, while a selection often needs more: the employee's department, or a part's warehouse, stock and price. Instead of widening `LookupFields`, mark the field with `ValueChangeCallback="true"`:

```xml
<FormField FieldName="emp_rowid" RelationProgId="Employee" ValueChangeCallback="true">
  <RelationFieldMappings>
    <FieldMapping SourceField="sys_id"        DestinationField="ref_emp_id" />
    <FieldMapping SourceField="sys_name"      DestinationField="ref_emp_name" />
    <FieldMapping SourceField="dept_rowid"    DestinationField="dept_rowid"    LookupOnly="true" />
    <FieldMapping SourceField="ref_dept_id"   DestinationField="ref_dept_id"   LookupOnly="true" />
    <FieldMapping SourceField="ref_dept_name" DestinationField="ref_dept_name" LookupOnly="true" />
  </RelationFieldMappings>
</FormField>
```

When the user picks an employee or types a value into the field, the UI calls `FieldValueChange` on **the form being edited** (here the leave request) with the field, its new value and a copy of the row:

- For a relation field the server reads the picked row from the related form and returns every mapping's value, the ones the lookup did not show included. The row is read under the related form's lookup rules, so an id the user could not have picked returns an error instead of data.
- The answer is written into the row; its errors and warnings are shown to the user.
- Any other field can use the same flag: the form's BO overrides `FieldValueChange`, calls the base method, and adds values by field name, for example a part number that brings back the price and checks the stock. The method is described in the [API method reference](../api/api-method-reference.md).

Only the user's own change calls back. Values a callback writes, the writes of a lookup pick and clearing a lookup never call back again, even when their fields carry the flag, so one change makes at most one call. DefineEditor's relation dialog ticks the flag by default when a mapping's source is not in the related form's `LookupFields`. The reasons for the design are in [ADR-058](../../../maintainers/adr/adr-058-field-value-change-callback.md).

---

## 4. Examples

The following examples use three simplified `FormSchema` definitions. The SQL shown is what `SqlFormCommandBuilder` produces, with its line breaks compacted:

- `Project` — `pm_rowid` references `Employee`, `owner_dept_rowid` references `Department`
- `Employee` — `dept_rowid` references `Department`
- `Department` — `pm_rowid` references `Employee` (department head)

All three are `company` forms, so every table carries `sys_company_id` (see
[ADR-062](../../../maintainers/adr/adr-062-row-level-tenancy.md)). A join between two `company` forms also matches the
company of the joined row to the main row's (`AND B.[sys_company_id] = A.[sys_company_id]`): a foreign key holds a row id,
which could point at a row of another company sharing the database. The builder writes it on the same line as the `ON`;
the examples break it onto its own line for reading. The form repository then confines the main table to the session's
company with an outer condition on `A.[sys_company_id]`, a parameter of its own that the examples below leave out (it
also shifts the numbering of the other parameters). SQL you write by hand has to do both itself.

### Example 1: Master-Only Query (No JOIN)

```csharp
// Resolve defineAccess via DI (e.g. inject in BO / Service ctor)
var projectSchema = defineAccess.GetFormSchema("Project");
var builder = new SqlFormCommandBuilder(projectSchema, defineAccess);
var command = builder.BuildSelect("Project", new FormSelectQuery { SelectFields = "sys_id,sys_name" });
```

**Generated SQL:**
```sql
SELECT A.[sys_id], A.[sys_name]
FROM [ft_project] A
```

No reference fields are used — no JOIN is produced.

### Example 2: WHERE Triggers a JOIN

```csharp
var filter = new FilterCondition("ref_pm_name", ComparisonOperator.StartsWith, "Chang");
var command = builder.BuildSelect("Project",
    new FormSelectQuery { SelectFields = "sys_id,sys_name", Filter = filter });
```

**Generated SQL:**
```sql
SELECT A.[sys_id], A.[sys_name]
FROM [ft_project] A
LEFT JOIN [st_employee] B ON A.[pm_rowid] = B.[sys_rowid]
    AND B.[sys_company_id] = A.[sys_company_id]
WHERE B.[sys_name] LIKE @p0
```

The WHERE clause uses `ref_pm_name` (from `Employee`), so the JOIN to `Employee` is added automatically.

### Example 3: ORDER BY Triggers a Multi-level JOIN

```csharp
var sortFields = new SortFieldCollection
{
    new SortField("ref_pm_dept_name", SortDirection.Asc)
};
var command = builder.BuildSelect("Project",
    new FormSelectQuery { SelectFields = "sys_id,sys_name", SortFields = sortFields });
```

**Generated SQL:**
```sql
SELECT A.[sys_id], A.[sys_name]
FROM [ft_project] A
LEFT JOIN [st_employee] B ON A.[pm_rowid] = B.[sys_rowid]
    AND B.[sys_company_id] = A.[sys_company_id]
LEFT JOIN [st_department] C ON B.[dept_rowid] = C.[sys_rowid]
    AND C.[sys_company_id] = A.[sys_company_id]
ORDER BY C.[sys_name] ASC
```

`ref_pm_dept_name` traverses `Project → Employee → Department` (two levels); the `FormSchema` chain is walked recursively.

### Example 4: Multiple Reference Fields

```csharp
var command = builder.BuildSelect("Project",
    new FormSelectQuery { SelectFields = "sys_id,sys_name,ref_owner_dept_name,ref_pm_dept_name" });
```

**Generated SQL:**
```sql
SELECT A.[sys_id], A.[sys_name],
       B.[sys_name] AS [ref_owner_dept_name],
       D.[sys_name] AS [ref_pm_dept_name]
FROM [ft_project] A
LEFT JOIN [st_department] B ON A.[owner_dept_rowid] = B.[sys_rowid]
    AND B.[sys_company_id] = A.[sys_company_id]
LEFT JOIN [st_employee]   C ON A.[pm_rowid]         = C.[sys_rowid]
    AND C.[sys_company_id] = A.[sys_company_id]
LEFT JOIN [st_department] D ON C.[dept_rowid]       = D.[sys_rowid]
    AND D.[sys_company_id] = A.[sys_company_id]
```

Two reference fields walk different `FormSchema` chains; the branching JOINs are created automatically.

### Example 5: Composite Filter

```csharp
var filterGroup = FilterGroup.All(
    FilterCondition.Contains("sys_name", "Project"),
    FilterCondition.Equal("ref_pm_name", "Chang"));
var sortFields = new SortFieldCollection
{
    new SortField("sys_id", SortDirection.Asc)
};
var command = builder.BuildSelect("Project",
    new FormSelectQuery { SelectFields = "sys_id,sys_name", Filter = filterGroup, SortFields = sortFields });
```

**Generated SQL:**
```sql
SELECT A.[sys_id], A.[sys_name]
FROM [ft_project] A
LEFT JOIN [st_employee] B ON A.[pm_rowid] = B.[sys_rowid]
    AND B.[sys_company_id] = A.[sys_company_id]
WHERE (A.[sys_name] LIKE @p0 AND B.[sys_name] = @p1)
ORDER BY A.[sys_id] ASC
```

Only `FormSchema` definitions actually referenced are joined — unused relations are never joined.

---

## 5. Implementation Mapping

| Component | Role |
|---|---|
| `Polhem.Definition.Forms.FormSchema` / `FormField` | source of truth (business entities and relations) |
| `Polhem.Db.Dml.SelectContextBuilder` | recursively walks the `FormSchema` chain to produce `TableJoin` and `QueryFieldMapping` collections |
| `Polhem.Db.Dml.SelectBuilder` | builds the `SELECT` clause |
| `Polhem.Db.Dml.FromBuilder` | builds the `FROM` clause (including JOINs) |
| `Polhem.Db.Dml.WhereBuilder` | builds the `WHERE` clause with parameterization |
| `Polhem.Db.Dml.SortBuilder` | builds the `ORDER BY` clause |
| `Polhem.Db.Dml.SelectCommandBuilder` | combines the four sub-builders (plus `LimitBuilder` for `skip` / `take` paging) into a final SELECT `DbCommandSpec`; before building, it refuses a filter or sort field the form table does not declare, and any field the framework protects (see [`ProtectedFields`](../../../src/Polhem.Definition/ProtectedFields.cs)) |
| `Polhem.Db.Dml.DeleteCommandBuilder` | produces a single-table DELETE `DbCommandSpec` from a `FormSchema` and a `FilterNode` (used by `Delete()`; no JOIN, identifiers quoted per dialect). Insert/Update are no longer per-row: `DataFormRepository.Save` builds a `DataTableUpdateSpec` via `TableSchemaCommandBuilder` and applies it through `DataAdapter.Update` (see [ADR-024](../../../maintainers/adr/adr-024-dataform-save-dataadapter.md)) |
| `Polhem.Db.Dml.IFormCommandBuilder` | per-dialect entry point (`SqlFormCommandBuilder`, `PgFormCommandBuilder`, `MySqlFormCommandBuilder`, `OracleFormCommandBuilder`, `SqliteFormCommandBuilder`); methods `Build{Select,Count,Delete}` delegate to the shared cores above |

---

## 6. When to Use / Not Use

### 6.1 Use It For

- `FormSchema`-driven CRUD operations (NoCode / LowCode tracks)
- Systems that need dynamic fields, customization, or multi-tenancy
- UI list / filter / sort scenarios (directly configured by `FormSchema`)
- Environments requiring hot updates of field or relation definitions

### 6.2 Do Not Use It For

- Reporting / aggregation / batch import — write the SQL in a custom repository derived from `RepositoryBase`, which the BO calls
- Composite-key JOINs, non-equi JOINs, subqueries, CTEs
- Performance-critical hot paths
- Scenarios where dynamic fields aren't needed and the cost of recompiling for ORM is acceptable

> **Dual-track strategy: `FormSchema`-driven CRUD is generated by the framework; arbitrary SQL goes in a custom repository that the BO calls.**
> See [development-cookbook.md](../guides/development-cookbook.md).

---

## 7. Limitations and Design Tradeoffs

The following "limitations" are deliberate tradeoffs aligned with the `FormSchema` worldview, not gaps:

| Limitation | Rationale |
|---|---|
| JOINs are equi-joins on the foreign key (FK = PK), plus the company match when both forms are `company` forms | `FormSchema` RelationFields always reference `RowId` via equality; the company match keeps a foreign key from reaching another company's row |
| JOINs target physical tables only (no subquery / CTE / TVF) | `FormSchema` maps to physical tables; there is no "subquery-as-form" concept |
| Main table alias is fixed to `A` | aligned with `SelectContextBuilder`'s alias generator (`A → B → ... → Z → ZA → ZB`, skipping SQL keywords) |
| Filters and sorts name only fields the form declares | a column that can be compared can be read one comparison at a time, so the form's field list bounds what a query can reach; an undeclared or protected field throws `InvalidOperationException` |
| No simultaneous master-detail composition | master / detail are composed via multiple `DataTable` instances in a `DataSet`, handled at the BO layer |

---

## 8. Further Reading

- [Architecture Overview](../architecture/architecture-overview.md): the overall Polhem architecture
- [ADR-005: FormSchema-Driven Architecture](../../../maintainers/adr/adr-005-formschema-driven.md): the upstream design decision behind this approach
- [ADR-058: Field Change Callback](../../../maintainers/adr/adr-058-field-value-change-callback.md): why a field change fills the row from its own form's BO
- [Terminology Reference](../reference/terminology.md): EN/ZH terminology mapping
- [Polhem.Db README](../../../src/Polhem.Db/README.md): Polhem.Db package overview
- [Development Cookbook](../guides/development-cookbook.md): FormSchema-driven development and the dual-track strategy
