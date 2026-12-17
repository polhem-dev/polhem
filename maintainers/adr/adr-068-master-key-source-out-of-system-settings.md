# ADR-068: The master key source leaves `SystemSettings` and is chosen by the host through `IMasterKeyProvider`

## Status

**Accepted (2026-12-17)**

Partially supersedes [ADR-015](adr-015-master-key-environment-default.md): the source is no longer set in
`SystemSettings`, while its default, the `POLHEM_MASTER_KEY` environment variable, still holds.

## Context

`SystemSettings.SecurityKeySettings.MasterKeySource` named where a backend host read the master key: a file
(`Type=File`) or an environment variable (`Type=Environment`, `POLHEM_MASTER_KEY` by default, ADR-015). The master key
decrypts `ApiEncryptionKey` and `ConfigEncryptionKey`, which `SystemSettings` stores encrypted, and
`ConfigEncryptionKey` in turn decrypts the `enc:` database passwords in `DatabaseSettings`.

Two problems follow from keeping the source in that file:

- **The settings cannot be shared.** A deployment with several backend hosts keeps a copy of `SystemSettings.xml` and
  `DatabaseSettings.xml` on each host and syncs every change by hand. Moving the two into shared storage (the database,
  issue #666) needs a file that every host can read as it is. Where the key of *this* host lives is a per-host value,
  and a file that has to be read before the key is known cannot itself be the place that says where the key is.
- **The sources are fixed.** The two `MasterKeySourceType` values were the only choices. A key vault, a cloud secret
  manager or a hardware module could not be used without a framework change.

## Decision

### 1. `SystemSettings` has no master key source

`SecurityKeySettings` keeps only the encrypted keys. `MasterKeySource` and `MasterKeySourceType` are removed, together
with the static `MasterKeyProvider` that read them; nothing is kept as `[Obsolete]` or ignored.

`SystemSettingsLoader.Load` **refuses** a file that still has `SecurityKeySettings/MasterKeySource` and says where the
source is set now. Ignoring the element would let a deployment that relied on `Type=File` start against the default
environment variable without a word, and fail later at the first decryption with an unrelated message, or not at all
on a host where that variable happens to hold another key.

ADR-052 allows the break in a 1.x minor version; the migration is in the release notes of that version.

### 2. The host supplies an `IMasterKeyProvider`

```csharp
public interface IMasterKeyProvider
{
    byte[] GetMasterKey();
}
```

- It lives in `Polhem.Definition.Security` next to the other key policy types, and needs only the BCL.
- `EnvironmentMasterKeyProvider` (the default, `POLHEM_MASTER_KEY`) and `FileMasterKeyProvider` carry the behavior of
  the two former source types, owner-only creation of a missing key file included.
- The host passes an **instance**, not a DI registration: `PolhemFrameworkOptions.MasterKeyProvider` for
  `AddPolhemFramework`, `PolhemBackendOptions.MasterKeyProvider` for `AddPolhemBackend`. The key is needed while the
  services are being registered, to decrypt the keys the registrations use, so a service resolved from the container
  would come too late.
- The method is **synchronous**. It is called once during registration, which is synchronous; a provider over an
  asynchronous store blocks for that one call. An asynchronous signature would push the asynchrony into every
  registration path for a single call at startup.

### 3. `AddPolhemBackend` also reads the host configuration

The `Polhem:MasterKeySource` section (`Type` `Environment` or `File`, `Value`, `AutoCreate`) chooses one of the two
framework providers without code, for example in `appsettings.Development.json`. A relative file path is resolved
against the definition folder, as before. A provider set in code wins over the section; without either, the default
environment variable applies. An unknown `Type` or an `AutoCreate` that is not a boolean stops the host.

The templates put a `File` source with `AutoCreate` in `appsettings.Development.json`, so a new application starts
with no setup, and production falls back to the environment variable.

### 4. Every host of one deployment uses the same master key

The shared settings carry values encrypted with the master key, so every backend host that reads them must hold that
key. Auto-creating a key (`AutoCreate`, the `autoCreate` constructor argument) is for a single development host only:
two hosts would each create their own.

Rotating the master key means decrypting the stored keys and database passwords with the old key, encrypting them with
the new one, and deploying the new key to every host at the same time. The framework does not automate it.

## Consequences

- The definition files no longer differ between hosts on account of the master key, which issue #666 needs.
- A host can keep the key in any store by implementing one method.
- Existing deployments must act once: remove the element from `SystemSettings.xml`, and move a `File` source or a
  non-default variable into the host configuration or code.
- `polhem-db` takes `--master-key-file` and `--master-key-env` instead of reading the source from the file.

## Alternatives considered

### Keep `MasterKeySource` in `SystemSettings` and ignore it when shared

Rejected. The file would mean different things depending on where it was read from, and the per-host value would
still have to be kept apart from the shared one.

### Move only the source description into the host configuration

The first draft of this decision. It removed the per-host value from the shared file, but still fixed the sources to a
file and an environment variable. The interface costs one more type and opens every other store.

### Register the provider in DI

Rejected for the reason in decision 2: the key is needed before the container exists.
