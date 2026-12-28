using System.ComponentModel;
using Polhem.Core.Serialization;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;

namespace Polhem.Definition.UnitTests.Settings
{
    /// <summary>
    /// Tests for <see cref="CommonConfiguration.IsMultiTenant"/> in the system settings file.
    /// </summary>
    public class MultiTenantSettingTests
    {
        [Fact]
        [DisplayName("System settings are for one organization by default and do not write the setting")]
        public void Default_IsNotWritten()
        {
            string xml = XmlCodec.Serialize(new SystemSettings());

            Assert.DoesNotContain("IsMultiTenant", xml, StringComparison.Ordinal);
            Assert.False(XmlCodec.Deserialize<SystemSettings>(xml)!.CommonConfiguration.IsMultiTenant);
        }

        [Theory]
        [InlineData("en")]
        [InlineData("zh-TW")]
        [DisplayName("The settings example of the database settings guide describes a deployment for several customers and survives a round trip")]
        public void GuideExample_Deserializes(string language)
        {
            string guide = File.ReadAllText(Path.Combine(RepoRoot.Find(), "docs", language, "database", "database-settings-guide.md"));
            int start = guide.IndexOf("<SystemSettings>", StringComparison.Ordinal);
            int end = guide.IndexOf("</SystemSettings>", start, StringComparison.Ordinal) + "</SystemSettings>".Length;

            var settings = XmlCodec.Deserialize<SystemSettings>(guide[start..end])!;

            Assert.True(settings.CommonConfiguration.IsMultiTenant);
            Assert.True(XmlCodec.Deserialize<SystemSettings>(XmlCodec.Serialize(settings))!.CommonConfiguration.IsMultiTenant);
        }
    }
}
