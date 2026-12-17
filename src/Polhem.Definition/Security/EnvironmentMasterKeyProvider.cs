namespace Polhem.Definition.Security
{
    /// <summary>
    /// Reads the master key, in Base64, from an environment variable.
    /// </summary>
    /// <remarks>
    /// This is the source a host uses when it names none (ADR-015): a container or a cloud host only has to inject
    /// <see cref="DefaultVariableName"/>, typically from a secret store shared by every host of the deployment.
    /// </remarks>
    public sealed class EnvironmentMasterKeyProvider : IMasterKeyProvider
    {
        /// <summary>
        /// The variable read when no other name is given: <c>POLHEM_MASTER_KEY</c>.
        /// </summary>
        public const string DefaultVariableName = "POLHEM_MASTER_KEY";

        /// <summary>
        /// Initializes a provider that reads <see cref="DefaultVariableName"/>.
        /// </summary>
        public EnvironmentMasterKeyProvider()
            : this(DefaultVariableName, autoCreate: false)
        {
        }

        /// <summary>
        /// Initializes a provider that reads the named variable.
        /// </summary>
        /// <param name="variableName">The environment variable that holds the key.</param>
        public EnvironmentMasterKeyProvider(string variableName)
            : this(variableName, autoCreate: false)
        {
        }

        /// <summary>
        /// Initializes a provider that reads the named variable and, when <paramref name="autoCreate"/> is set, creates a
        /// key for this process when the variable is unset.
        /// </summary>
        /// <param name="variableName">The environment variable that holds the key.</param>
        /// <param name="autoCreate">Whether a missing key is generated and stored in the variable of this process.</param>
        /// <remarks>
        /// WARNING: a created key lives only in this process's environment, so nothing encrypted with it can be read by
        /// another process. It suits tests, tools and single-process demos; never enable it on a deployment with more
        /// than one host, where every host would create a different key.
        /// </remarks>
        public EnvironmentMasterKeyProvider(string variableName, bool autoCreate)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(variableName);
            VariableName = variableName;
            AutoCreate = autoCreate;
        }

        /// <summary>
        /// Gets the environment variable that holds the key.
        /// </summary>
        public string VariableName { get; }

        /// <summary>
        /// Gets whether a missing key is generated for this process.
        /// </summary>
        public bool AutoCreate { get; }

        /// <inheritdoc/>
        /// <exception cref="InvalidOperationException">
        /// The variable is unset and <see cref="AutoCreate"/> is off, or its value is not valid Base64.
        /// </exception>
        public byte[] GetMasterKey()
        {
            string? value = Environment.GetEnvironmentVariable(VariableName);

            if (string.IsNullOrWhiteSpace(value))
            {
                if (!AutoCreate)
                    throw new InvalidOperationException($"The master key environment variable '{VariableName}' is not set.");

                // Stored in the process environment so every later reader in this process, such as a second host
                // built by the same test run, finds the same key.
                value = MasterKeyText.Generate();
                Environment.SetEnvironmentVariable(VariableName, value);
            }

            return MasterKeyText.Decode(value, $"the environment variable '{VariableName}'");
        }

        /// <summary>
        /// Returns a description of the provider.
        /// </summary>
        public override string ToString() => $"Environment ({VariableName})";
    }
}
