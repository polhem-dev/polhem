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
| `create` | Creates the databases named in DatabaseSettings that do not exist, and the master key file `--master-key-file` names when it is missing |
| `check` | Opens a connection to each database in DatabaseSettings |
| `upgrade` | Builds or upgrades the tables registered in DbCategorySettings; `--table` limits it to named tables, `--dry-run` only lists the statements |
| `add-company-column` | Adds the company column and company-led unique indexes to the company table schemas that lack them, which `upgrade` asks for before it runs; `--dry-run` only lists them |
| `seed-admin` | Creates the first administrator, a company and the access between them |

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

The tool redistributes the database drivers; their licenses are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
