using Polhem.Core;

namespace Polhem.Definition.Security
{
    /// <summary>
    /// Reads the master key, in Base64, from a file.
    /// </summary>
    public sealed class FileMasterKeyProvider : IMasterKeyProvider
    {
        /// <summary>
        /// The file name used when a configured file source names none: <c>Master.key</c> in the definition folder.
        /// </summary>
        public const string DefaultFileName = "Master.key";

        private const int ReadRetryCount = 5;
        private const int ReadRetryDelayMs = 50;

        /// <summary>
        /// Initializes a provider that reads the given file.
        /// </summary>
        /// <param name="filePath">The key file. A relative path is resolved against the current directory.</param>
        public FileMasterKeyProvider(string filePath)
            : this(filePath, autoCreate: false)
        {
        }

        /// <summary>
        /// Initializes a provider that reads the given file and, when <paramref name="autoCreate"/> is set, creates it
        /// with a new key when it does not exist.
        /// </summary>
        /// <param name="filePath">The key file. A relative path is resolved against the current directory.</param>
        /// <param name="autoCreate">Whether a missing file is created with a new key.</param>
        /// <remarks>
        /// WARNING: never enable <paramref name="autoCreate"/> on a deployment with more than one host. Each host would
        /// create its own file with a different key, and none of them could read what another encrypted. It suits
        /// development and a single-host install.
        /// </remarks>
        public FileMasterKeyProvider(string filePath, bool autoCreate)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            FilePath = Path.GetFullPath(filePath);
            AutoCreate = autoCreate;
        }

        /// <summary>
        /// Gets the full path of the key file.
        /// </summary>
        public string FilePath { get; }

        /// <summary>
        /// Gets whether a missing file is created with a new key.
        /// </summary>
        public bool AutoCreate { get; }

        /// <inheritdoc/>
        /// <exception cref="FileNotFoundException">The file does not exist and <see cref="AutoCreate"/> is off.</exception>
        /// <exception cref="InvalidOperationException">The file is empty or its content is not valid Base64.</exception>
        public byte[] GetMasterKey() => MasterKeyText.Decode(ReadKeyText(), $"the file '{FilePath}'");

        /// <summary>
        /// Returns a description of the provider.
        /// </summary>
        public override string ToString() => $"File ({FilePath})";

        private string ReadKeyText()
        {
            if (!File.Exists(FilePath))
            {
                if (!AutoCreate)
                    throw new FileNotFoundException("Master key file not found: " + FilePath, FilePath);

                // Atomically create the file so concurrent callers (e.g. parallel test hosts
                // sharing a Define folder) don't overwrite each other's keys. If another
                // process wins the race, fall through to read the key it just wrote. The file is
                // created owner-only in the same step (see FileWriteOwnerOnlyText), so the key never
                // sits in a file with default permissions, not even briefly.
                string newKey = MasterKeyText.Generate();
                try
                {
                    FileUtilities.FileWriteOwnerOnlyText(FilePath, newKey, overwrite: false);
                    return newKey;
                }
                catch (IOException) when (File.Exists(FilePath))
                {
                    // Another process created the file between our File.Exists check and the
                    // create-if-absent move; fall through to read the winning key.
                }
            }

            return ReadAllTextShared(FilePath);
        }

        /// <summary>
        /// Reads the entire file with <see cref="FileShare.ReadWrite"/> so concurrent
        /// readers do not collide with the brief write/truncate lock held by another
        /// process during file creation. Retries on transient <see cref="IOException"/>.
        /// </summary>
        /// <param name="filePath">The file path.</param>
        private static string ReadAllTextShared(string filePath)
        {
            int attempt = 0;
            while (true)
            {
                try
                {
                    using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var reader = new StreamReader(fs);
                    return reader.ReadToEnd();
                }
                catch (IOException) when (attempt < ReadRetryCount - 1)
                {
                    Thread.Sleep(ReadRetryDelayMs);
                    attempt++;
                }
            }
        }
    }
}
