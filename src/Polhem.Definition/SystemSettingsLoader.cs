using System.Xml;
using Polhem.Core.Serialization;
using Polhem.Definition.Settings;

namespace Polhem.Definition
{
    /// <summary>
    /// Loads <see cref="SystemSettings"/> from disk during application bootstrap.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This loader has no service dependencies and is safe to call before any other
    /// framework component is initialized. It is intended for the boot-time read
    /// (one-shot, before <c>AddPolhemFramework</c>).
    /// </para>
    /// <para>
    /// Runtime access (cached, file-watch-aware) continues to go through the
    /// DI-resolved <c>IDefineAccess.GetSystemSettings()</c>; this loader does not
    /// replace that path.
    /// </para>
    /// <para>
    /// Typical boot-time usage:
    /// <code>
    /// var paths = new PathOptions { DefinePath = "..." };
    /// var settings = SystemSettingsLoader.Load(paths);
    /// SysInfo.Initialize(settings.CommonConfiguration);
    /// services.AddPolhemFramework(settings.BackendConfiguration, paths);
    /// </code>
    /// </para>
    /// </remarks>
    public static class SystemSettingsLoader
    {
        /// <summary>
        /// Loads <see cref="SystemSettings"/> from the file path derived from the
        /// supplied <see cref="PathOptions"/>.
        /// </summary>
        /// <param name="paths">The path options that locate <c>SystemSettings.xml</c>.</param>
        /// <returns>The deserialized <see cref="SystemSettings"/> instance.</returns>
        /// <exception cref="FileNotFoundException">
        /// Thrown when the resolved file does not exist.
        /// </exception>
        public static SystemSettings Load(PathOptions paths)
        {
            ArgumentNullException.ThrowIfNull(paths);
            return Load(paths.GetSystemSettingsFilePath());
        }

        /// <summary>
        /// Loads <see cref="SystemSettings"/> from an explicit file path.
        /// </summary>
        /// <param name="filePath">Absolute or relative path to the XML file.</param>
        /// <returns>The deserialized <see cref="SystemSettings"/> instance.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="filePath"/> is null or whitespace.
        /// </exception>
        /// <exception cref="FileNotFoundException">
        /// Thrown when the file does not exist.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the file still sets <c>SecurityKeySettings/MasterKeySource</c>, which the host no longer reads.
        /// </exception>
        public static SystemSettings Load(string filePath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

            if (!File.Exists(filePath))
                throw new FileNotFoundException(
                    $"SystemSettings file not found: {filePath}", filePath);

            using (var stream = File.OpenRead(filePath))
            {
                RejectMasterKeySource(stream, Path.GetFileName(filePath));
            }
            return XmlCodec.DeserializeFromFile<SystemSettings>(filePath)!;
        }

        /// <summary>
        /// Loads <see cref="SystemSettings"/> from XML text, such as a definition read from a database.
        /// </summary>
        /// <param name="xml">The serialized settings.</param>
        /// <param name="sourceName">Names where the XML came from, in the error message.</param>
        /// <returns>The deserialized <see cref="SystemSettings"/> instance.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="xml"/> or <paramref name="sourceName"/> is null or whitespace.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the XML still sets <c>SecurityKeySettings/MasterKeySource</c>, which the host no longer reads, or
        /// does not deserialize.
        /// </exception>
        public static SystemSettings LoadXml(string xml, string sourceName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(xml);
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

            using (var text = new StringReader(xml))
            {
                RejectMasterKeySource(text, sourceName);
            }
            return XmlCodec.Deserialize<SystemSettings>(xml)
                ?? throw new InvalidOperationException($"{sourceName} does not hold SystemSettings.");
        }

        /// <summary>
        /// Throws when the settings still name a master key source.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: the element is refused rather than ignored. The serializer would skip it silently, and a
        /// deployment that set <c>Type</c> to <c>File</c> would then read the default environment variable and fail
        /// with an error that does not mention the file it used to read.
        /// </remarks>
        private static void RejectMasterKeySource(Stream stream, string sourceName)
        {
            using var reader = XmlReader.Create(stream, CreateReaderSettings());
            RejectMasterKeySource(reader, sourceName);
        }

        private static void RejectMasterKeySource(TextReader text, string sourceName)
        {
            using var reader = XmlReader.Create(text, CreateReaderSettings());
            RejectMasterKeySource(reader, sourceName);
        }

        private static XmlReaderSettings CreateReaderSettings()
            => new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

        private static void RejectMasterKeySource(XmlReader reader, string sourceName)
        {
            var path = new List<string>();
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.EndElement)
                {
                    path.RemoveAt(path.Count - 1);
                    continue;
                }
                if (reader.NodeType != XmlNodeType.Element) continue;

                if (path.Count > 0
                    && string.Equals(path[^1], "SecurityKeySettings", StringComparison.Ordinal)
                    && string.Equals(reader.LocalName, "MasterKeySource", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"{sourceName} sets SecurityKeySettings/MasterKeySource, which is no longer read. " +
                        "Remove the element and choose the master key source at the host: the Polhem:MasterKeySource " +
                        "configuration section (Type is File or Environment, Value is the path or the variable name), " +
                        "or an IMasterKeyProvider in the host options. With neither, the host reads the " +
                        "POLHEM_MASTER_KEY environment variable.");
                }
                if (!reader.IsEmptyElement) path.Add(reader.LocalName);
            }
        }
    }
}
