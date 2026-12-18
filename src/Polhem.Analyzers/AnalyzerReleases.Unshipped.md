; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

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
