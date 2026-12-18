using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Polhem.Analyzers.Definitions
{
    /// <summary>
    /// A definition file parsed with line information, for the rules that report at one of its attributes.
    /// </summary>
    internal sealed class XmlDefinitionFile
    {
        private XmlDefinitionFile(string path, SourceText text, XElement root)
        {
            Path = path;
            Text = text;
            Root = root;
        }

        /// <summary>
        /// Gets the path of the file.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Gets the source text of the file.
        /// </summary>
        public SourceText Text { get; }

        /// <summary>
        /// Gets the document root element.
        /// </summary>
        public XElement Root { get; }

        /// <summary>
        /// Creates a location for the specified attribute within this file.
        /// </summary>
        /// <param name="attribute">The attribute to locate.</param>
        /// <returns>The location of the attribute.</returns>
        public Location CreateLocation(XAttribute attribute) => XmlAttributeLocator.Create(Path, Text, attribute);

        /// <summary>
        /// Parses an additional file.
        /// </summary>
        /// <param name="file">The file.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The parsed file, or <c>null</c> when it is unreadable or not well-formed XML.</returns>
        public static XmlDefinitionFile? TryLoad(AdditionalText file, CancellationToken cancellationToken)
        {
            var text = file.GetText(cancellationToken);
            var root = text is null ? null : DefinitionDocumentLoader.TryLoad(text)?.Root;
            return root is null ? null : new XmlDefinitionFile(file.Path, text!, root);
        }
    }
}
