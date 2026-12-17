using System.ComponentModel;
using Polhem.Core.Security;
using Polhem.Business.Providers;
using Polhem.Definition;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Hosting.DependencyInjection;

namespace Polhem.Hosting.UnitTests
{
    public class PolhemFrameworkIntegrationTests
    {
        [Fact]
        [DisplayName("AddPolhemFramework with a valid configuration and a master key file it may create registers the services and returns the IServiceCollection")]
        public void AddPolhemFramework_ValidConfigurationAutoCreateKey_RegistersServices()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), $"polhem-fw-{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                var services = new ServiceCollection();
                var configuration = new BackendConfiguration();
                var pathOptions = new PathOptions { DefinePath = tempDir };

                // The provider creates Master.key in tempDir. This also covers `DecryptSecurityKeys`,
                // `CacheInfo.Initialize` and the `AddSingleton` registration paths.
                var keyFile = Path.Combine(tempDir, "Master.key");
                var result = services.AddPolhemFramework(configuration, pathOptions, new PolhemFrameworkOptions
                {
                    MasterKeyProvider = new FileMasterKeyProvider(keyFile, autoCreate: true),
                });

                Assert.Same(services, result);
                Assert.True(services.Count > 0);
                Assert.True(File.Exists(keyFile));
            }
            finally
            {
                try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { /* best effort */ }
            }
        }

        [Fact]
        [DisplayName("AddPolhemFramework configured with StaticApiEncryptionKeyProvider resolves the static key provider")]
        public void AddPolhemFramework_StaticApiEncryptionKeyProvider_ResolvesStaticProvider()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), $"polhem-fw-static-{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                string masterKeyBase64 = AesCbcHmacKeyGenerator.GenerateBase64CombinedKey();
                byte[] masterKey = Convert.FromBase64String(masterKeyBase64);
                File.WriteAllText(Path.Combine(tempDir, "Master.key"), masterKeyBase64);

                string encryptedApiKey = EncryptionKeyProtector.GenerateEncryptedKey(masterKey);

                var configuration = new BackendConfiguration();
                configuration.SecurityKeySettings.ApiEncryptionKey = encryptedApiKey;
                configuration.Components.ApiEncryptionKeyProvider =
                    "Polhem.Business.Providers.StaticApiEncryptionKeyProvider, Polhem.Business";

                var services = new ServiceCollection();
                var pathOptions = new PathOptions { DefinePath = tempDir };
                // This test prepares its own Master.key file, so the file provider must be passed explicitly. Otherwise
                // the framework reads the `POLHEM_MASTER_KEY` environment variable, which does not match the master
                // key generated here, and HMAC verification fails.
                services.AddPolhemFramework(configuration, pathOptions, new PolhemFrameworkOptions
                {
                    MasterKeyProvider = new FileMasterKeyProvider(Path.Combine(tempDir, "Master.key")),
                });

                // Resolving `IApiEncryptionKeyProvider` exercises the static branch of the private
                // `CreateApiEncryptionKeyProvider`.
                using var sp = services.BuildServiceProvider();
                var provider = sp.GetRequiredService<IApiEncryptionKeyProvider>();

                Assert.IsType<StaticApiEncryptionKeyProvider>(provider);
            }
            finally
            {
                try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { /* best effort */ }
            }
        }
    }
}
