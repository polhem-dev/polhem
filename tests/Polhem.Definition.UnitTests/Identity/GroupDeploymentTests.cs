using System.ComponentModel;
using Polhem.Core.Serialization;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;

namespace Polhem.Definition.UnitTests.Identity
{
    /// <summary>
    /// Tests for <see cref="GroupDeployment"/> and the settings it is read from.
    /// </summary>
    public class GroupDeploymentTests
    {
        private static SystemSettings Settings(bool isGroup, string headCompanyId = " HQ ")
        {
            var settings = new SystemSettings();
            settings.CommonConfiguration.IsGroupDeployment = isGroup;
            settings.BackendConfiguration.HeadCompanyId = headCompanyId;
            return settings;
        }

        [Fact]
        [DisplayName("A group's head company matches whatever the case of the setting or the id")]
        public void Constructor_Group_HeadCompanyIsNormalized()
        {
            var group = new GroupDeployment(Settings(isGroup: true));

            Assert.True(group.IsGroup);
            Assert.Equal("hq", group.HeadCompanyId);
            Assert.True(group.IsHeadCompany("hq"));
            Assert.True(group.IsHeadCompany("HQ"));
            Assert.False(group.IsHeadCompany("sub"));
        }

        [Fact]
        [DisplayName("A deployment that is not a group ignores the head company")]
        public void Constructor_NotGroup_IgnoresGroupSettings()
        {
            var group = new GroupDeployment(Settings(isGroup: false));

            Assert.False(group.IsGroup);
            Assert.Empty(group.HeadCompanyId);
            Assert.False(group.IsHeadCompany("hq"));
        }

        [Fact]
        [DisplayName("A group without a head company setting has no head company, a blank id included")]
        public void IsHeadCompany_NoHeadCompany_IsFalse()
        {
            var group = new GroupDeployment(Settings(isGroup: true, headCompanyId: ""));

            Assert.False(group.IsHeadCompany(""));
            Assert.False(group.IsHeadCompany(null));
        }

        [Fact]
        [DisplayName("The group settings survive the XML round trip")]
        public void SystemSettings_GroupSettings_RoundTrip()
        {
            string xml = XmlCodec.Serialize(Settings(isGroup: true, headCompanyId: "hq"));

            var restored = new GroupDeployment(XmlCodec.Deserialize<SystemSettings>(xml)!);
            Assert.True(restored.IsHeadCompany("hq"));
        }

        [Theory]
        [InlineData("en")]
        [InlineData("zh-TW")]
        [DisplayName("The group settings example of the database settings guide describes a group")]
        public void GuideExample_Deserializes(string language)
        {
            string guide = File.ReadAllText(Path.Combine(RepoRoot.Find(), "docs", language, "database", "database-settings-guide.md"));
            int start = guide.IndexOf("<SystemSettings>", StringComparison.Ordinal);
            int end = guide.IndexOf("</SystemSettings>", start, StringComparison.Ordinal) + "</SystemSettings>".Length;

            var group = new GroupDeployment(XmlCodec.Deserialize<SystemSettings>(guide[start..end])!);

            Assert.True(group.IsHeadCompany("hq"));
        }

        [Fact]
        [DisplayName("System settings without the group settings describe no group and write none of them")]
        public void SystemSettings_Default_WritesNoGroupSettings()
        {
            string xml = XmlCodec.Serialize(new SystemSettings());

            Assert.DoesNotContain("IsGroupDeployment", xml, StringComparison.Ordinal);
            Assert.DoesNotContain("HeadCompanyId", xml, StringComparison.Ordinal);
            Assert.False(new GroupDeployment(XmlCodec.Deserialize<SystemSettings>(xml)!).IsGroup);
        }
    }
}
