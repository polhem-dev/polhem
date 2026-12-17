# ADR-069: A backend host can read `SystemSettings` and `DatabaseSettings` from its common database

## Status

**Accepted (2026-12-17)**

Partially supersedes [ADR-018](adr-018-db-define-storage.md): its bootstrap split, under which the two settings always
stay as files, now holds only for a host that names no common database. The rest of ADR-018 stands.

## Context

ADR-018 moved every definition into `st_define` except `SystemSettings` and `DatabaseSettings`. `DatabaseSettings`
says how to reach the databases, so it could not live in a database it describes, and `SystemSettings` was read before
any service existed. A deployment with several backend hosts therefore kept a copy of both files on each host and
synced every change by hand. [ADR-068](adr-068-master-key-source-out-of-system-settings.md) removed the one per-host
value the shared file held, the master key source, which left the connection to the database itself as the only thing
a host has to know before it can read anything.

## Decision

### 1. The bootstrap connection is the common database

A host that sets `Polhem:CommonDatabase:DatabaseType` and `Polhem:CommonDatabase:ConnectionString` in its
configuration, or `PolhemBackendOptions.CommonDatabase` in code, reads both settings from the `st_define` table of that
database at startup. Setting the section is what turns the mode on; a section with only one of the two keys stops the
host.

The common database is already the one every host shares: the sessions, the cache-notify table and the framework's own
tables live there. A separate "settings database" would be one more connection to configure and keep reachable, with
nothing gained.

The connection string is taken as it is, in plain text: the host injects it as a secret (an environment variable, a key
vault through the configuration system). It cannot be `enc:`-encrypted, because the key that decrypts database
passwords is itself in the `SystemSettings` row this connection is needed to read.

### 2. The stored `DatabaseSettings` holds no `common` item

The host adds the `common` item from its own configuration to what it reads. A stored `common` item stops the host,
since two sources for the same connection would disagree sooner or later, and the stored one could not be the one the
host used to read it. Saving removes the item again before writing.

### 3. The debug mode and the type allowlist stay with each host

`CommonConfiguration.IsDebugMode` and `CommonConfiguration.AllowedTypeNamespaces` weaken the host's defences: debug mode
puts exception details in API responses and accepts the `none` payload encryptor, and the allowlist widens which types
the serializers will create. In a shared row, one change would switch them for every host at once, including the
production ones. So in this mode they come from the host's `Polhem:Security` section (`IsDebugMode`, and
`AllowedTypeNamespaces` as an array or a `|`-separated string), a stored value for either stops the host, and saving
writes them back empty. The section is refused when no common database is set, since a host reading
`SystemSettings.xml` keeps both values in that file.

The payload encryptor, the API key settings and the rest of `BackendConfiguration` stay in the shared row. They have to
match across the hosts of one deployment, which is the reason to share them. The encryptor cannot be weakened from the
row either: the only choices are `aes-cbc-hmac` and `none`, and `none` is refused outside debug mode, which the row no
longer controls.

### 4. Writing `st_define` is deployment authority

The shared row is not a lower-trust input than the files it replaces. `BackendComponents` names the types the host
loads for token validation, key protection, caching and definition access, and `ProgramSettings` and `PluginSettings`
name the business object types; a type name may point to an assembly on any path the host can read. Whoever can write
`st_define` can therefore change what code every host runs, exactly as whoever can write the definition folder could
before. Decision 3 keeps two switches per host because a mistaken save of them weakens every host silently; it does
not make the row safe to hand to anyone else. Grant write access to `st_define` only to the people and tools that
deploy the application.

Moving `BackendComponents` to the host configuration was considered and rejected: the business object type names in
the other settings would still load from the row, and every host would gain one more section to keep identical.

### 5. Every other definition lives in the same database

A host in this mode keeps its definitions in `DbDefineStorage` over the common database, read and saved through
`CacheDefineAccess`; a different `BackendComponents.DefineStorage` or `BackendComponents.DefineAccess` stops the host,
since another access would save the settings to the definition folder while the caches read the database. Mixing a shared settings row with per-host definition files would
bring back the sync problem this decision removes.

### 6. The source is decided once, at startup, with no fallback

`AddPolhemBackend` chooses between the files and the database before it registers anything, and everything that reads
or saves the two settings afterwards goes through the chosen `ISettingsStorage`. A missing row stops the host and names
the row; the host never falls back to a file. A silent fallback would let two hosts of one deployment run on different
settings without anyone noticing.

### 7. A saved change reaches the other hosts through cache-notify

Saving either setting writes one cache-notify record under the key `"{TypeName}:*"`, the convention the other
definitions use, and every host's poller drops its cached copy. Settings that are read only while the services are
registered (the component type names, the payload options) do not take effect until a restart; the host logs a warning
naming each one that changed.

## Consequences

- One row per setting replaces one file per host. Importing the existing files into the database, and creating or
  upgrading the database from the common connection, are left to the database manager (issue #672).
- The definition folder is still found in this mode, since the master key file and the customization folder may live
  there, but nothing is materialized into it.
- `ISettingsStorage` is public: `FileSettingsStorage` and `DbDefineStorage` implement it, and the settings caches and
  `CacheDefineAccess` read and save through it.
- The settings storage opens its own connection to the common database, through a connection manager that knows only
  that item. The registered `IDbConnectionManager` reads `DatabaseSettings`, so it cannot be the one that reads it.

## Alternatives considered

### A separate settings database or service

A dedicated store (another database, a configuration service) was rejected: it adds a connection that every host must
reach before it can start, while the common database is one they reach already.

### Accept an encrypted bootstrap connection string

Encrypting the connection string with the master key was considered. The host's configuration would then hold a secret
that has to be decrypted with another secret the host already has, and secret injection by the hosting platform covers
the same need.

### Keep the security switches in the shared row

Rejected for the reason in decision 3: one mistaken save would turn debug mode on for every production host.
