# Polhem.DbManager

[繁體中文](https://github.com/polhem-dev/polhem/blob/main/tools/DbManager/README.zh-TW.md)

The database manager of the [Polhem](https://github.com/polhem-dev/polhem) framework, packaged as a .NET tool. It
creates, checks and upgrades the databases a definition folder describes, for SQL Server, PostgreSQL, MySQL, Oracle and
SQLite, without an application project. DefineEditor runs it for its database work.

## Run

```bash
dotnet tool install --global Polhem.DbManager
polhem-db check --define ./Define
```

Or run it once without installing it, at a chosen version:

```bash
dotnet tool exec Polhem.DbManager@<version> -- upgrade --define ./Define
```

`--define` names the definition folder, the one that holds `SystemSettings.xml`; without it the current directory is
used. Run `polhem-db --help` for the commands and their options.

| Command | What it does |
|---------|--------------|
| `import` | Writes every definition of the folder into `st_define` in the common database, for hosts that read their settings from there (see below); `--dry-run` only lists what would change, `--replace-settings` lets it replace stored settings that differ, `--no-defaults` leaves out the framework's default definitions |
| `create` | Creates the databases named in DatabaseSettings that do not exist, and the master key file `--master-key-file` names when it is missing |
| `check` | Opens a connection to each database in DatabaseSettings |
| `upgrade` | Builds or upgrades the tables registered in DbCategorySettings; `--table` limits it to named tables, `--dry-run` only lists the statements |
| `add-company-column` | Adds the company column and company-led unique indexes to the company table schemas that lack them, which `upgrade` asks for before it runs; `--dry-run` only lists them |
| `seed-admin` | Creates the first administrator, a company and the access between them |
| `rebuild-group-accounts` | For each tenant with a head company, writes the copies of the head company's accounts in the other companies' databases again, for instance after a database was moved or restored |
| `operator add`, `operator disable`, `operator reset` | Creates, disables or gives a new password to a deployment operator account; the password comes from `POLHEM_OPERATOR_PASSWORD` or a prompt |

The commands are those an application's server runs with `dotnet run -- db <command>`, described with their exit codes
in [Initializing a New Deployment](https://github.com/polhem-dev/polhem/blob/main/docs/en/database/database-settings-guide.md#7-initializing-a-new-deployment).
The tool reads the definition folder the way the server does. The master key comes from the `POLHEM_MASTER_KEY`
environment variable, or from the variable `--master-key-env` names, or from the file `--master-key-file` names (a relative
path is under `--define`, as for the server); pass the source the server uses. When the variable is not set, the tool runs only if SystemSettings holds no encrypted key;
otherwise it names the variable to set. A missing key file is created by `create` only, the way the server creates one: a new key in a file only its owner
can read, reported by path (the key itself is never printed). The other commands fail without it, so a mistyped path
does not leave a second key behind.

A SQLite item with a relative path is refused: such a path is resolved against the working directory of the process
that opens it, which for an application is its server's directory, so the tool would use a different file. Use an
absolute path, a path under `|DataDirectory|`, which the tool resolves to the folder that holds the definition folder
as `AddPolhemBackend` does for the server, or run the `db` commands from the server project. See
[SQLite File Paths](https://github.com/polhem-dev/polhem/blob/main/docs/en/database/database-settings-guide.md#27-sqlite-file-paths).

## Settings in the common database

When the backend hosts read their settings from the common database, set the same two variables for the tool that the
hosts set, `Polhem__CommonDatabase__DatabaseType` and `Polhem__CommonDatabase__ConnectionString`. The commands then read
the settings stored in that database; `--define` names only the folder a relative master key file and `|DataDirectory|`
are under. When the hosts name their master key source in configuration (`Polhem__MasterKeySource__Type`, `__Value`,
`__AutoCreate`), set those variables too and pass no `--master-key-*` option: the tool then reads the key the same way. A
relative `Value` is under `--define` (the current directory without it), so pass the hosts' definition folder or an
absolute path. `AutoCreate` applies to `create` only; the other commands fail when the key file is missing.

`import` puts them there. It writes `SystemSettings.xml`, `DatabaseSettings.xml` and every other definition of the folder
named by `--define`, with the framework's default definitions for those the folder lacks, and creates the common
database and its `st_define` and `st_cache_notify` tables when they are missing. A stored definition that differs from
the folder is replaced, and the running hosts reload it (a setting read only at startup applies after a restart, and
the hosts log a warning naming it); one the folder does not hold is left alone. A definition whose file name differs
from its own ProgId, layout id, table name or language is refused, since the hosts look it up by both. Stored settings
that differ from the folder's are not replaced unless `--replace-settings` is given, and then nothing is written: a
folder from another environment would give every host its databases and keys. The settings are
refused on the grounds a host refuses them: a `common` database item (the hosts add it from their own configuration), a
value for `IsDebugMode` or `AllowedTypeNamespaces` (each host's `Polhem:Security` section), or a master key source. They
are stored as they are, so encrypted keys and `enc:` passwords stay encrypted and `import` needs no master key. Writing
`st_define` decides what every host loads, so run it only with the rights to deploy the application. `import` warns of
each database server or item whose password is not encrypted with `enc:`: it is stored as it is, readable by anyone who
can read the common database.

A first deployment runs, with the variables set:

```bash
polhem-db import --define ./Define
polhem-db create
polhem-db upgrade
polhem-db seed-admin --company <id>
```

`--tenant <id>` is required as well for a new company when `CommonConfiguration.IsMultiTenant` is true.

How the hosts read the stored settings is described in
[Settings shared by several hosts](https://github.com/polhem-dev/polhem/blob/main/src/Polhem.Hosting/README.md#settings-shared-by-several-hosts).

The tool redistributes the database drivers; their licenses are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
