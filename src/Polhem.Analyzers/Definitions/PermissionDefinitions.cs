using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Polhem.Analyzers.Definitions
{
    /// <summary>
    /// The function registry (<c>ProgramSettings.xml</c>) and the permission models (<c>PermissionModels.xml</c>)
    /// supplied to one compilation, read the way the framework composes them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The composition this mirrors is <c>ComposedPermissionModels.Compose</c> in <c>Polhem.Definition</c>: a later
    /// model whose id repeats an earlier one (ignoring case) is dropped with its members; a ProgId belongs to the
    /// first model that lists it, compared ordinally; a function no model lists belongs to the model whose id is its
    /// ProgId (ignoring case), and otherwise to an implicit model that can grant whatever it offers.
    /// </para>
    /// <para>
    /// A company's own models live in its database and can move a function to another model, so the rules built on
    /// this report what the definitions alone produce.
    /// </para>
    /// </remarks>
    internal sealed class PermissionDefinitions
    {
        private PermissionDefinitions(
            XmlDefinitionFile? programs,
            IReadOnlyList<ProgramEntry> programEntries,
            XmlDefinitionFile? models,
            IReadOnlyList<PermissionModelEntry> modelEntries)
        {
            Programs = programs;
            ProgramEntries = programEntries;
            Models = models;
            ModelEntries = modelEntries;
        }

        /// <summary>
        /// Gets the function registry file, or <c>null</c> when none was supplied.
        /// </summary>
        public XmlDefinitionFile? Programs { get; }

        /// <summary>
        /// Gets the registered functions, in document order.
        /// </summary>
        public IReadOnlyList<ProgramEntry> ProgramEntries { get; }

        /// <summary>
        /// Gets the permission models file, or <c>null</c> when none was supplied.
        /// </summary>
        public XmlDefinitionFile? Models { get; }

        /// <summary>
        /// Gets the models the composition keeps, in document order.
        /// </summary>
        public IReadOnlyList<PermissionModelEntry> ModelEntries { get; }

        /// <summary>
        /// Reads both files from the additional files of a compilation.
        /// </summary>
        /// <param name="additionalFiles">The additional files supplied to the compilation.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The definitions; either file is absent when it was not supplied or could not be read.</returns>
        public static PermissionDefinitions Create(IEnumerable<AdditionalText> additionalFiles, CancellationToken cancellationToken)
        {
            XmlDefinitionFile? programs = null;
            XmlDefinitionFile? models = null;
            foreach (var file in additionalFiles)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (programs is null && DefinitionFileNames.IsProgramSettings(file.Path))
                    programs = XmlDefinitionFile.TryLoad(file, cancellationToken);
                else if (models is null && DefinitionFileNames.IsPermissionModels(file.Path))
                    models = XmlDefinitionFile.TryLoad(file, cancellationToken);
            }

            return new PermissionDefinitions(programs, ReadPrograms(programs), models, ReadModels(models));
        }

        /// <summary>
        /// Finds the model a registered function belongs to under the definitions.
        /// </summary>
        /// <param name="progId">The function's ProgId.</param>
        /// <returns>The model, or <c>null</c> when the function gets an implicit model.</returns>
        public PermissionModelEntry? FindModelOf(string progId)
        {
            foreach (var model in ModelEntries)
            {
                if (model.Members.Any(member => string.Equals(member.ProgId, progId, StringComparison.Ordinal)))
                    return model;
            }

            return ModelEntries.FirstOrDefault(model => string.Equals(model.ModelId, progId, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Finds a registered function by its ProgId.
        /// </summary>
        /// <param name="progId">The ProgId to look up.</param>
        /// <param name="comparison">How to compare the ProgIds.</param>
        /// <returns>The function, or <c>null</c> when none is registered under it.</returns>
        public ProgramEntry? FindProgram(string progId, StringComparison comparison)
            => ProgramEntries.FirstOrDefault(program => string.Equals(program.ProgId, progId, comparison));

        private static List<ProgramEntry> ReadPrograms(XmlDefinitionFile? file)
        {
            var entries = new List<ProgramEntry>();
            if (file is null)
                return entries;

            foreach (var item in file.Root.Descendants("ProgramItem"))
            {
                var progId = item.Attribute("ProgId");
                if (progId is null || progId.Value.Length == 0)
                    continue;

                var actions = item.Attribute("Actions");
                entries.Add(new ProgramEntry(progId.Value, actions, SplitActions(actions?.Value)));
            }

            return entries;
        }

        private static List<PermissionModelEntry> ReadModels(XmlDefinitionFile? file)
        {
            var entries = new List<PermissionModelEntry>();
            if (file is null)
                return entries;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var model in file.Root.Descendants("PermissionModel"))
            {
                var modelId = model.Attribute("ModelId")?.Value;
                if (string.IsNullOrEmpty(modelId) || !seen.Add(modelId!))
                    continue;

                var actions = new HashSet<string>(StringComparer.Ordinal);
                foreach (var rule in model.Elements("Rules").Elements("PermissionRule"))
                {
                    foreach (var action in SplitActions(rule.Attribute("Action")?.Value))
                        actions.Add(action);
                }

                var members = model.Elements("Members").Elements("PermissionModelMember")
                    .Select(member => member.Attribute("ProgId"))
                    .Where(progId => progId is not null && progId.Value.Length > 0)
                    .Select(progId => new PermissionModelMemberEntry(progId!.Value, progId))
                    .ToList();

                entries.Add(new PermissionModelEntry(modelId!, actions, members));
            }

            return entries;
        }

        // A flags enum is written by XmlSerializer as its member names separated by spaces.
        private static IReadOnlyList<string> SplitActions(string? value)
            => value is null
                ? Array.Empty<string>()
                : value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    }
}
