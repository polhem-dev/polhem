using System.ComponentModel;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;

namespace Polhem.Definition.UnitTests.Identity
{
    /// <summary>
    /// Tests of <see cref="CompanyRolePermissions.BuildPermissionModels"/>: the company's model rows become
    /// <see cref="PermissionModels"/> that <see cref="ComposedPermissionModels"/> can read.
    /// </summary>
    public class CompanyPermissionModelsTests
    {
        private static readonly string[] s_p01P02 = { "P01", "P02" };

        [Fact]
        [DisplayName("BuildPermissionModels turns the model, rule and member rows into one model each")]
        public void BuildPermissionModels_Rows_BecomeModels()
        {
            var snapshot = new CompanyRolePermissions("C001", [], [],
                [new PermissionModelRow("Sales", "Sales documents")],
                [
                    new PermissionModelRuleRow("Sales", PermissionActions.Read, ScopeStrategy.Dept),
                    new PermissionModelRuleRow("Sales", PermissionActions.Update, ScopeStrategy.Own),
                ],
                [new PermissionModelMemberRow("Sales", "P01"), new PermissionModelMemberRow("Sales", "P02")]);

            var model = snapshot.BuildPermissionModels().Models!["Sales"];

            Assert.Equal("Sales documents", model.DisplayName);
            Assert.Equal(PermissionActions.Read | PermissionActions.Update, model.Actions);
            Assert.Equal(ScopeStrategy.Own, model.Rules![PermissionActions.Update.ToString()].Scope);
            Assert.Equal(s_p01P02, model.Members!.Select(m => m.ProgId));
        }

        [Fact]
        [DisplayName("A rule or member whose model has no row creates the model under its id")]
        public void BuildPermissionModels_OrphanRows_CreateTheModel()
        {
            var snapshot = new CompanyRolePermissions("C001", [], [], [],
                [new PermissionModelRuleRow("Sales", PermissionActions.Read, ScopeStrategy.Inherit)],
                [new PermissionModelMemberRow("Billing", "P01")]);

            var models = snapshot.BuildPermissionModels().Models!;

            Assert.Equal("Sales", models["Sales"].DisplayName);
            Assert.Equal("P01", Assert.Single(models["Billing"].Members!).ProgId);
        }

        [Fact]
        [DisplayName("Each call builds a new instance, so a caller cannot change the cached snapshot")]
        public void BuildPermissionModels_ReturnsNewInstanceEachCall()
        {
            var snapshot = new CompanyRolePermissions("C001", [], [],
                [new PermissionModelRow("Sales", "Sales documents")], [], []);

            Assert.NotSame(snapshot.BuildPermissionModels(), snapshot.BuildPermissionModels());
        }

        [Fact]
        [DisplayName("The constructor without model rows leaves the company without models of its own")]
        public void Constructor_WithoutModelRows_HasNoModels()
        {
            var snapshot = new CompanyRolePermissions("C001", [], []);

            Assert.Empty(snapshot.Models);
            Assert.Empty(snapshot.BuildPermissionModels().Models!);
        }
    }
}
