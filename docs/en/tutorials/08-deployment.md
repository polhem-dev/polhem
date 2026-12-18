# Deployment: a Container, the Master Key and PostgreSQL

[繁體中文](../../zh-TW/tutorials/08-deployment.md)

About 40 minutes · Complete code: [`samples/Tutorial/Step08`](../../../samples/Tutorial/Step08/)

> Take the site out of development. It goes into a container image, reads its master key from the environment, and
> keeps its data in PostgreSQL instead of a SQLite file. The definitions do not change: only where the site runs,
> and which database its settings name.

You continue with the site of [chapter 7](07-front-ends.md). To start here instead, copy `samples/Tutorial/Step07`.
You need [Docker](https://docs.docker.com/get-started/get-docker/) with Compose.

## 1. What changes outside development

| | Development | Production |
|---|---|---|
| Master key | `Define/Master.key`, created on the first run (`appsettings.Development.json`) | The `POLHEM_MASTER_KEY` environment variable |
| Database | SQLite, `northwind.db` beside the project | PostgreSQL, in its own container |
| Database settings | `Define/DatabaseSettings.xml` in the project | A file outside the image, given to the container when it starts |

The ASP.NET Core image runs in the `Production` environment, so the site does not read `appsettings.Development.json`
there, and asks for the key in `POLHEM_MASTER_KEY`, the framework's default.

## 2. Register the PostgreSQL driver

The framework ships no database driver. Add the PostgreSQL one:

```bash
dotnet add package Npgsql
```

Register it beside SQLite in `Program.cs`. Both stay: which one a database uses is up to `DatabaseSettings.xml`.

[Program.cs](../../../samples/Tutorial/Step08/Program.cs#drivers "snippet")

## 3. Build an image

Create `Dockerfile` in the project folder:

[Dockerfile](../../../samples/Tutorial/Step08/Dockerfile "snippet")

- The first stage publishes the site; the second runs it on the smaller ASP.NET Core image, as a user that is not
  root.
- `Define` and `Customize` are copied beside the site, which finds them in its content root, `/app`. The site adds the
  framework's default definitions to `Define` when it starts, so that user owns the folder.
- `PROJECT` is `.` for a project built from its own folder. The sample sets it, because it builds from the root of
  the Polhem repository.

Keep what development creates out of the image, with `Dockerfile.dockerignore` beside it:

[Dockerfile.dockerignore](../../../samples/Tutorial/Step08/Dockerfile.dockerignore "snippet")

The development master key, the SQLite database and the production secrets stay out. The container gets its secrets
when it starts.

## 4. The database settings for production

Production names another database. Create `deploy/DatabaseSettings.xml`:

[deploy/DatabaseSettings.example.xml](../../../samples/Tutorial/Step08/deploy/DatabaseSettings.example.xml "snippet")

- One `DatabaseServer` holds the connection; the three database items name it and a database. All three use one
  PostgreSQL database here, like the single SQLite file before.
- `Host=db` is the name of the database service in the Compose file below.
- Put the database password in `Password`, and keep the file out of source control. The site reads it as it is
  and logs a warning that it is not encrypted; the
  [database settings guide](../database/database-settings-guide.md#26-password-encryption) describes the
  `ConfigEncryptionKey` that encrypts it.

The sample commits this file as `DatabaseSettings.example.xml` with an empty password, and ignores the real one.

## 5. Run the site and its database

Create `docker-compose.yml`:

[docker-compose.yml](../../../samples/Tutorial/Step08/docker-compose.yml "snippet")

- `db` is PostgreSQL. Its data is in the volume `db-data`, so it outlives the container.
- `site` gets the master key from the environment, and the production database settings mounted over the image's
  `Define/DatabaseSettings.xml`.
- An application that references the Polhem packages replaces the sample's `build` section with `build: .`.

Compose reads `POLHEM_MASTER_KEY` and `POSTGRES_PASSWORD` from a `.env` file beside it. Create it, and keep it out of
source control:

```bash
echo "POLHEM_MASTER_KEY=$(openssl rand -base64 64 | tr -d '\n')" > .env
echo "POSTGRES_PASSWORD=<the password in deploy/DatabaseSettings.xml>" >> .env
```

The master key is 64 random bytes in Base64. Keep a copy where your other secrets are: every start of the site needs
the same key, and every host of one deployment shares it.

Build the image, start the database, and run the database commands in a container of the image. Arguments after the
service name go to the site, as `dotnet run --` did:

```bash
docker compose build
docker compose up -d db
docker compose run --rm site db upgrade
POLHEM_ADMIN_PASSWORD='<a password>' docker compose run --rm -e POLHEM_ADMIN_PASSWORD site db seed-admin --company northwind --company-name "Northwind Traders"
docker compose up -d site
```

The roles of chapter 5 and the customization code of chapter 6 are SQL; run them with `psql` in the database
container:

```bash
docker compose exec -T db psql -U northwind -d northwind < roles.sql
docker compose exec -T db psql -U northwind -d northwind -c "UPDATE st_company SET customize_id = 'traders' WHERE sys_id = 'northwind'"
```

`roles.sql` assigns roles to `clerk` and `viewer`; create them with `db seed-admin` first, as chapter 5 did.

## 6. Try it

Open <http://localhost:8080> and sign in. The site is the one of the earlier chapters, now on PostgreSQL. Save a
category, then recreate the site's container:

```bash
docker compose up -d --force-recreate site
```

The category is still there: the data lives in the database, not in the container.

Start the image without a key, and it stops at once:

```bash
docker run --rm step08-site
```

It reports that `POLHEM_MASTER_KEY` is not set. (`step08-site` is the name Compose gave the image; yours is named
after your project folder.)

The site's log has lines that are expected here:

- The database password is not encrypted (section 4).
- ASP.NET Core keeps its data protection keys inside the container, so they do not survive recreating it. A
  deployment with more than one container of the site configures a place they share.
- `libgssapi_krb5.so.2` cannot be loaded. Npgsql looks for the Kerberos library, which the image does not have; the
  password sign-in does not use it.

The container serves plain HTTP on port 8080. In production, put it behind a reverse proxy or load balancer that
terminates HTTPS.

## What you have

The tutorial's application in a container, with its master key from the environment and its data in PostgreSQL.
The forms, rules, permissions and translations are the same definitions you wrote in development.

That is the end of the series. The [docs index](../README.md) leads to the reference for each part: the definition
files, the database settings, permissions and customization.
