namespace Polhem.Definition.Security
{
    /// <summary>
    /// Supplies the master key, the root key that decrypts the other keys in
    /// <see cref="Polhem.Definition.Settings.SecurityKeySettings"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The framework ships <see cref="EnvironmentMasterKeyProvider"/> and <see cref="FileMasterKeyProvider"/>. A host
    /// that keeps the key elsewhere, such as a key vault or a hardware security module, implements this interface in its
    /// own assembly and passes an instance to the host options; the framework itself takes no dependency on that store.
    /// </para>
    /// <para>
    /// The host calls <see cref="GetMasterKey"/> once while it registers its services, before the service provider
    /// exists, so an implementation cannot rely on dependency injection. An implementation over an asynchronous source
    /// blocks for that one call.
    /// </para>
    /// <para>
    /// Every host of one deployment must obtain the same key: the keys in <see cref="Polhem.Definition.Settings.SecurityKeySettings"/>
    /// are encrypted with it, and a transport key derived from it must match on every host that serves the same
    /// clients. The hosts may read it from different places.
    /// </para>
    /// </remarks>
    public interface IMasterKeyProvider
    {
        /// <summary>
        /// Returns the master key.
        /// </summary>
        /// <returns>The master key bytes.</returns>
        /// <exception cref="InvalidOperationException">The key cannot be found or is not valid.</exception>
        byte[] GetMasterKey();
    }
}
