; Shipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md
;
; POLHEM4001 to POLHEM4004 are reserved and never reused. See DiagnosticIds.ReservedIds.

## Release 1.0.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------------|----------|-------------------------------------------------------------------
POLHEM1001 | Polhem.Definition | Error | FormSchemaCategoryIdAnalyzer — CategoryId must be an accepted database scope
POLHEM1002 | Polhem.Definition | Error | DbCategorySettingsScopeAnalyzer — DbCategory Id must be an accepted database scope
POLHEM1003 | Polhem.Definition | Error | FieldDbTypeAnalyzer — DbType must be a member of the field type enumeration
POLHEM1004 | Polhem.Definition | Error | FieldListReferenceAnalyzer — field lists must only reference declared fields
POLHEM1005 | Polhem.Definition | Error | RelationMappingAnalyzer — a relation mapping must target a declared field
POLHEM1006 | Polhem.Definition | Warning | RelationMappingAnalyzer — a relation field should be populated by a mapping
POLHEM1007 | Polhem.Definition | Error | DuplicateFieldNameAnalyzer — a table must not declare the same field twice
POLHEM1008 | Polhem.Definition | Info | PermissionModelAnalyzer — a form schema with no PermissionModelId is open to every authenticated caller
POLHEM2001 | Polhem.Definition | Warning | FormSchemaTableRegistrationAnalyzer — table must be registered under the declared scope
POLHEM2002 | Polhem.Definition | Warning | SidecarDefinitionAnalyzer — a table schema must exist under the folder matching the scope
POLHEM2003 | Polhem.Definition | Error | RelationReferenceAnalyzer — a relation field must reference an existing FormSchema
POLHEM2004 | Polhem.Definition | Error | RelationReferenceAnalyzer — a relation mapping must read a declared field
POLHEM2005 | Polhem.Definition | Warning | SidecarDefinitionAnalyzer — a FormSchema should have a corresponding FormLayout
POLHEM2006 | Polhem.Definition | Warning | PersistedFieldAnalyzer — a persisted field must exist in the table schema
POLHEM2007 | Polhem.Definition | Info | LanguageCoverageAnalyzer — cultures should cover the same translation keys
POLHEM3001 | Polhem.Business | Warning | BusinessObjectAccessControlAnalyzer — a business object API method must declare access control
POLHEM3002 | Polhem.Definition | Warning | DefinitionCollectionPropertyAnalyzer — a framework collection property must use a framework collection type
POLHEM3003 | Polhem.Business | Warning | ExecFuncAccessControlAnalyzer — an ExecFunc handler method must declare access control
POLHEM4005 | Polhem.Serialization | Warning | CollectionAddOverloadAnalyzer — a framework collection should expose a single public Add
POLHEM4006 | Polhem.Serialization | Error | ParameterlessConstructorAnalyzer — a serialized type must have a public parameterless constructor

## Release 1.13.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
POLHEM3004 | Polhem.Repository | Warning | RepositoryDbAccessFactoryAnalyzer — a repository must create its database access through CreateDbAccess

## Release 1.14.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
POLHEM2008 | Polhem.Definition | Error | RelationFieldTypeAnalyzer — a relation field must declare the type of its source field

## Release 1.17.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
POLHEM1009 | Polhem.Definition | Warning | RemovedPermissionModelIdAnalyzer — a form schema must not carry the removed PermissionModelId attribute
POLHEM2009 | Polhem.Definition | Warning | PermissionModelMembershipAnalyzer — a permission model member must be a registered function
POLHEM2010 | Polhem.Definition | Warning | PermissionModelMembershipAnalyzer — a ProgId must be a member of one permission model only
POLHEM2011 | Polhem.Definition | Warning | PermissionModelMembershipAnalyzer — a function's model must cover every action it offers

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|--------------------
POLHEM1008 | Polhem.Definition | Info | PermissionModelAnalyzer — every form is now guarded by the model it is composed into
