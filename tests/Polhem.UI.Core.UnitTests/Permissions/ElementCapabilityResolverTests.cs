using System.ComponentModel;
using Polhem.Core.Data;
using Polhem.Definition.Forms;
using Polhem.Definition.Settings;
using Polhem.UI.Core.Permissions;

namespace Polhem.UI.Core.UnitTests.Permissions
{
    /// <summary>
    /// Pure-function decision tests for <see cref="ElementCapabilityResolver"/>: command CanPerform (any-of, keyed by ProgId,
    /// null snapshot), the two-step Read/Update downgrade of sensitive fields, and the intersection of grid actions.
    /// </summary>
    public class ElementCapabilityResolverTests
    {
        private static readonly ElementCapabilityResolver s_resolver = ElementCapabilityResolver.Default;

        // PO001 maps to PurchaseOrder. The master table has one ordinary field and one sensitive cost field (`SensitiveCategory=Cost`).
        private static FormSchema BuildSchema()
        {
            var schema = new FormSchema("PO001", "採購單") { PermissionModelId = "PurchaseOrder" };
            var table = schema.Tables!.Add("PO001", "採購單");
            table.Fields!.Add("sys_name", "單號", FieldDbType.String);
            table.Fields!.Add("total_cost", "成本", FieldDbType.Decimal).SensitiveCategory = SensitiveCategory.Cost;
            return schema;
        }

        private static Dictionary<string, PermissionActions> Caps(params (string model, PermissionActions action)[] entries)
        {
            var map = new Dictionary<string, PermissionActions>(StringComparer.Ordinal);
            foreach (var (model, action) in entries) { map[model] = action; }
            return map;
        }

        [Fact]
        [DisplayName("CanPerform allows an action the form's function holds")]
        public void CanPerform_GrantedAction_ReturnsTrue()
        {
            var caps = Caps(("PO001", PermissionActions.Create | PermissionActions.Read));

            Assert.True(s_resolver.CanPerform(BuildSchema(), PermissionActions.Create, caps));
        }

        [Fact]
        [DisplayName("CanPerform denies an action the form's function does not hold")]
        public void CanPerform_UngrantedAction_ReturnsFalse()
        {
            var caps = Caps(("PO001", PermissionActions.Create | PermissionActions.Read));

            Assert.False(s_resolver.CanPerform(BuildSchema(), PermissionActions.Delete, caps));
        }

        [Fact]
        [DisplayName("CanPerform treats combined flags as any-of: Save=Create|Update is allowed when either is held")]
        public void CanPerform_CombinedFlags_AnyOf()
        {
            var caps = Caps(("PO001", PermissionActions.Update)); // Only Update.

            Assert.True(s_resolver.CanPerform(BuildSchema(), PermissionActions.Create | PermissionActions.Update, caps));
        }

        [Fact]
        [DisplayName("CanPerform always allows an action of None (no bound command)")]
        public void CanPerform_NoneAction_ReturnsTrue()
        {
            var caps = Caps(("PO001", PermissionActions.None));

            Assert.True(s_resolver.CanPerform(BuildSchema(), PermissionActions.None, caps));
        }

        [Fact]
        [DisplayName("CanPerform reads the form's ProgId, not the model its FormSchema names")]
        public void CanPerform_KeysOnProgIdNotModel()
        {
            var caps = Caps(("PurchaseOrder", PermissionActions.Read));

            Assert.False(s_resolver.CanPerform(BuildSchema(), PermissionActions.Read, caps));
        }

        [Fact]
        [DisplayName("CanPerform denies a form without PermissionModelId whose ProgId is absent from the snapshot")]
        public void CanPerform_NoPermissionModelAndNoEntry_ReturnsFalse()
        {
            var schema = new FormSchema("PO001", "採購單"); // No PermissionModelId.
            var caps = Caps(("Other", PermissionActions.Read));

            Assert.False(s_resolver.CanPerform(schema, PermissionActions.Delete, caps));
        }

        [Fact]
        [DisplayName("CanPerform always allows when the snapshot is null (enforcement is off)")]
        public void CanPerform_NullSnapshot_ReturnsTrue()
        {
            Assert.True(s_resolver.CanPerform(BuildSchema(), PermissionActions.Delete, programCapabilities: null));
        }

        [Fact]
        [DisplayName("ResolveField does not restrict a non-sensitive field (None)")]
        public void ResolveField_NonSensitive_Allowed()
        {
            var caps = Caps(("Cost", PermissionActions.None));

            var cap = s_resolver.ResolveField(BuildSchema(), "sys_name", tableName: "", caps);

            Assert.Equal(FieldCapability.Allowed, cap);
        }

        [Fact]
        [DisplayName("ResolveField hides a sensitive field without Read")]
        public void ResolveField_SensitiveNoRead_Hidden()
        {
            var caps = Caps(("Cost", PermissionActions.None)); // No permission at all on Cost.

            var cap = s_resolver.ResolveField(BuildSchema(), "total_cost", tableName: "", caps);

            Assert.False(cap.Visible);
        }

        [Fact]
        [DisplayName("ResolveField makes a sensitive field read-only with Read but no Update")]
        public void ResolveField_SensitiveReadNoUpdate_ReadOnly()
        {
            var caps = Caps(("Cost", PermissionActions.Read));

            var cap = s_resolver.ResolveField(BuildSchema(), "total_cost", tableName: "", caps);

            Assert.True(cap.Visible);
            Assert.True(cap.ReadOnly);
        }

        [Fact]
        [DisplayName("ResolveField does not downgrade a sensitive field with Read and Update")]
        public void ResolveField_SensitiveReadUpdate_Allowed()
        {
            var caps = Caps(("Cost", PermissionActions.Read | PermissionActions.Update));

            var cap = s_resolver.ResolveField(BuildSchema(), "total_cost", tableName: "", caps);

            Assert.Equal(FieldCapability.Allowed, cap);
        }

        [Fact]
        [DisplayName("ResolveField does not restrict a sensitive field when the snapshot is null")]
        public void ResolveField_NullSnapshot_Allowed()
        {
            var cap = s_resolver.ResolveField(BuildSchema(), "total_cost", tableName: "", capabilities: null);

            Assert.Equal(FieldCapability.Allowed, cap);
        }
    }
}
