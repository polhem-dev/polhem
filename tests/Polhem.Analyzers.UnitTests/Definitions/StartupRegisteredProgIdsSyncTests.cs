using System.ComponentModel;
using Polhem.Analyzers.Definitions;
using Polhem.Business;

namespace Polhem.Analyzers.UnitTests.Definitions
{
    /// <summary>
    /// Keeps the analyzer's list of ProgIds registered at startup in sync with the framework's reserved ProgIds.
    /// </summary>
    /// <remarks>
    /// POLHEM2009 must not report a model member that the framework registers on its own, and the analyzer cannot
    /// reference <see cref="ReservedProgIds"/>.
    /// </remarks>
    public class StartupRegisteredProgIdsSyncTests
    {
        [Fact]
        [DisplayName("The analyzer's startup-registered ProgIds match ReservedProgIds")]
        public void All_MatchesReservedProgIds()
        {
            // Arrange
            var reserved = ReservedProgIds.All.Select(binding => binding.ProgId).OrderBy(id => id, StringComparer.Ordinal);

            // Act
            var listed = StartupRegisteredProgIds.All.OrderBy(id => id, StringComparer.Ordinal);

            // Assert
            Assert.Equal(reserved, listed);
        }
    }
}
