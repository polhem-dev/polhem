using System.ComponentModel;
using Polhem.Core.Security;
using Polhem.Definition.Security;

namespace Polhem.Definition.UnitTests.Security
{
    /// <summary>
    /// Tests for <see cref="EnvironmentMasterKeyProvider"/>.
    /// </summary>
    [Collection(Polhem.Definition.UnitTests.ProcessWideStateCollection.Name)]
    public class EnvironmentMasterKeyProviderTests
    {
        [Fact]
        [DisplayName("GetMasterKey returns the bytes of the named variable")]
        public void GetMasterKey_VariableSet_ReturnsBytes()
        {
            string variable = $"POLHEM_TEST_MK_{Guid.NewGuid():N}";
            byte[] expected = AesCbcHmacKeyGenerator.GenerateCombinedKey();
            Environment.SetEnvironmentVariable(variable, Convert.ToBase64String(expected));
            try
            {
                Assert.Equal(expected, new EnvironmentMasterKeyProvider(variable).GetMasterKey());
            }
            finally
            {
                Environment.SetEnvironmentVariable(variable, null);
            }
        }

        [Fact]
        [DisplayName("GetMasterKey throws InvalidOperationException naming the variable when it is unset and AutoCreate is off")]
        public void GetMasterKey_VariableUnset_ThrowsNamingVariable()
        {
            string variable = $"POLHEM_TEST_MK_MISSING_{Guid.NewGuid():N}";

            var ex = Assert.Throws<InvalidOperationException>(() => new EnvironmentMasterKeyProvider(variable).GetMasterKey());
            Assert.Contains(variable, ex.Message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("GetMasterKey with AutoCreate stores a new key in the process variable, and a second provider reads the same key")]
        public void GetMasterKey_VariableUnsetWithAutoCreate_StoresKeyForProcess()
        {
            string variable = $"POLHEM_TEST_MK_AUTO_{Guid.NewGuid():N}";
            try
            {
                byte[] created = new EnvironmentMasterKeyProvider(variable, autoCreate: true).GetMasterKey();

                Assert.NotEmpty(created);
                Assert.Equal(created, new EnvironmentMasterKeyProvider(variable).GetMasterKey());
            }
            finally
            {
                Environment.SetEnvironmentVariable(variable, null);
            }
        }

        [Fact]
        [DisplayName("GetMasterKey throws InvalidOperationException when the variable is not Base64")]
        public void GetMasterKey_InvalidBase64_ThrowsInvalidOperation()
        {
            string variable = $"POLHEM_TEST_MK_BAD_{Guid.NewGuid():N}";
            Environment.SetEnvironmentVariable(variable, "@@not-base64@@");
            try
            {
                var ex = Assert.Throws<InvalidOperationException>(() => new EnvironmentMasterKeyProvider(variable).GetMasterKey());
                Assert.IsType<FormatException>(ex.InnerException);
            }
            finally
            {
                Environment.SetEnvironmentVariable(variable, null);
            }
        }

        [Fact]
        [DisplayName("The parameterless constructor reads POLHEM_MASTER_KEY")]
        public void Constructor_Parameterless_ReadsDefaultVariable()
        {
            string? original = Environment.GetEnvironmentVariable(EnvironmentMasterKeyProvider.DefaultVariableName);
            var expected = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
            Environment.SetEnvironmentVariable(EnvironmentMasterKeyProvider.DefaultVariableName, Convert.ToBase64String(expected));
            try
            {
                var provider = new EnvironmentMasterKeyProvider();

                Assert.Equal("POLHEM_MASTER_KEY", provider.VariableName);
                Assert.Equal(expected, provider.GetMasterKey());
            }
            finally
            {
                Environment.SetEnvironmentVariable(EnvironmentMasterKeyProvider.DefaultVariableName, original);
            }
        }

        [Fact]
        [DisplayName("The constructor rejects a blank variable name")]
        public void Constructor_BlankName_Throws()
        {
            Assert.Throws<ArgumentException>(() => new EnvironmentMasterKeyProvider("  "));
        }
    }
}
