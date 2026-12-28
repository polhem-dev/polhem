using System.ComponentModel;
using Polhem.Definition.Identity;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Core.UnitTests.Operators
{
    /// <summary>The rules of tenants and head companies both shells' operator consoles share.</summary>
    public class OperatorTenantRulesTests
    {
        private static readonly CompanySummary[] s_companies =
        [
            new() { CompanyId = "hq", CompanyName = "Headquarters", TenantId = "northwind" },
            new() { CompanyId = "a", TenantId = "NORTHWIND" },
            new() { CompanyId = "lost" },
        ];

        [Theory]
        [InlineData("northwind", 2)]
        [InlineData("north", 0)]
        [InlineData("", 0)]
        [InlineData(null, 0)]
        [DisplayName("A tenant has the companies with its whole id, ignoring case, and no tenant has none")]
        public void CompaniesOf_ComparesWholeId(string? tenantId, int expected)
            => Assert.Equal(expected, OperatorTenantRules.CompaniesOf(s_companies, tenantId).Count);

        [Theory]
        [InlineData("", 3)]
        [InlineData(null, 3)]
        [InlineData("northwind", 2)]
        [DisplayName("A blank tenant filter lets every company through, those without a tenant included")]
        public void MatchesTenant_Blank_LetsAllThrough(string? tenantId, int expected)
            => Assert.Equal(expected, s_companies.Count(company => OperatorTenantRules.MatchesTenant(company, tenantId)));

        [Fact]
        [DisplayName("A company without a tenant cannot become the head company of the one organization")]
        public void HeadCompanyCandidates_LeaveOutCompaniesWithoutTenant()
            => Assert.Equal(["hq", "a"], OperatorTenantRules.HeadCompanyCandidates(s_companies).Select(company => company.CompanyId));

        [Fact]
        [DisplayName("The head companies start with none, name each company, and keep a present one that is not among them")]
        public void HeadCompanyChoices_KeepPresentHead()
        {
            Assert.Equal([("", "None"), ("hq", "hq – Headquarters"), ("a", "a"), ("lost", "lost")], Choices("HQ"));
            Assert.Equal([("", "None"), ("hq", "hq – Headquarters"), ("a", "a"), ("lost", "lost"), ("gone", "gone")], Choices("gone"));

            static IEnumerable<(string, string)> Choices(string head)
                => OperatorTenantRules.HeadCompanyChoices(s_companies, head, "None").Select(choice => (choice.Key, choice.Value));
        }

        [Fact]
        [DisplayName("An id finds its choice as the choice spells it, and an unknown id finds none")]
        public void FindChoice_IgnoresCase()
        {
            var choices = OperatorTenantRules.TenantChoices([new TenantSummary { TenantId = "acme", TenantName = "Acme" }]);

            Assert.Equal("acme", OperatorTenantRules.FindChoice(choices, "ACME"));
            Assert.Null(OperatorTenantRules.FindChoice(choices, string.Empty));
        }

        [Fact]
        [DisplayName("Saving a tenant sends the head company before the name, and nothing twice")]
        public async Task TenantEdit_SendsChangesOnce()
        {
            var edit = new OperatorTenantEdit(new TenantSummary { TenantName = "Old", HeadCompanyId = "hq" });
            List<string> sent = [];
            var isOffline = true;
            Task Save() => edit.SaveAsync("New", string.Empty,
                head => { sent.Add($"head={head}"); return Task.CompletedTask; },
                name =>
                {
                    if (isOffline) { throw new InvalidOperationException("offline"); }
                    sent.Add($"name={name}");
                    return Task.CompletedTask;
                });

            await Assert.ThrowsAsync<InvalidOperationException>(Save);
            isOffline = false;
            await Save();
            await Save();

            Assert.Equal(["head=", "name=New"], sent);
        }

        [Fact]
        [DisplayName("A head company whose answer was lost is sent again when it is set back, because the server may hold it")]
        public async Task TenantEdit_AnswerLost_SendsOriginalAgain()
        {
            var edit = new OperatorTenantEdit(new TenantSummary { TenantName = "Old", HeadCompanyId = "hq" });
            var held = "hq";
            var isAnswerLost = true;
            Task Save(string headCompanyId) => edit.SaveAsync("Old", headCompanyId,
                head =>
                {
                    held = head;
                    return isAnswerLost ? throw new InvalidOperationException("timeout") : Task.CompletedTask;
                },
                _ => throw new InvalidOperationException("The name did not change."));

            await Assert.ThrowsAsync<InvalidOperationException>(() => Save("a"));
            isAnswerLost = false;
            await Save("hq");

            Assert.Equal("hq", held);
        }

        [Theory]
        [InlineData("northwind", "acme", true)]
        [InlineData("northwind", "NORTHWIND", false)]
        [InlineData("", "acme", false)]
        [DisplayName("The tenant filter hides a new company of another tenant only, not the companies it hid before")]
        public void HidesNewCompany_ComparesNewCompanies(string filter, string tenantId, bool expected)
        {
            Assert.False(OperatorTenantRules.HidesNewCompany(s_companies, s_companies, filter));
            Assert.Equal(expected, OperatorTenantRules.HidesNewCompany(s_companies,
                [.. s_companies, new CompanySummary { CompanyId = "new", TenantId = tenantId }], filter));
        }
    }
}
