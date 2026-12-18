using System.ComponentModel;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Polhem.Analyzers.Definitions;

namespace Polhem.Analyzers.UnitTests.Definitions
{
    /// <summary>
    /// Tests for POLHEM1009 (a form schema must not carry the removed PermissionModelId attribute).
    /// </summary>
    public class RemovedPermissionModelIdAnalyzerTests
    {
        private const string SchemaPath = "Define/FormSchema/Product.FormSchema.xml";

        [Fact]
        [DisplayName("A form schema carrying PermissionModelId reports POLHEM1009 and names the model to join")]
        public void LeftoverAttribute_ReportsDiagnostic()
        {
            const string xml = """
                <?xml version="1.0" encoding="utf-8"?>
                <FormSchema ProgId="Product" CategoryId="company" PermissionModelId="Catalog">
                  <Tables />
                </FormSchema>
                """;

            // Act
            var diagnostics = AnalyzerRunner.Run(new RemovedPermissionModelIdAnalyzer(), (SchemaPath, xml));

            // Assert
            var diagnostic = Assert.Single(diagnostics);
            Assert.Equal("POLHEM1009", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);

            var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
            Assert.Contains("member of model 'Catalog'", message, StringComparison.Ordinal);
            Assert.Contains("'Product'", message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A form schema without PermissionModelId reports nothing")]
        public void NoAttribute_ReportsNothing()
        {
            const string xml = """
                <?xml version="1.0" encoding="utf-8"?>
                <FormSchema ProgId="Product" CategoryId="company">
                  <Tables />
                </FormSchema>
                """;

            // Act
            var diagnostics = AnalyzerRunner.Run(new RemovedPermissionModelIdAnalyzer(), (SchemaPath, xml));

            // Assert
            Assert.Empty(diagnostics);
        }
    }
}
