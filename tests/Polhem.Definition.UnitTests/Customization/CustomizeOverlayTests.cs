using System.ComponentModel;
using System.Reflection;
using Polhem.Definition.Customization;
using Polhem.Definition.Language;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;

namespace Polhem.Definition.UnitTests.Customization
{
    /// <summary>
    /// Tests for <see cref="CustomizeOverlay"/>: the selection granularity of each type, and the behavior when either layer is missing.
    /// This class is the selection algorithm shared by server and client, and whether the two sides agree depends entirely on it, so each granularity is pinned down separately.
    /// </summary>
    public class CustomizeOverlayTests
    {
        private static readonly PluginBinding[] s_pkgChain =
            [new("Pkg.Audit, Pkg", PluginStage.AfterSave), new("Pkg.Numbering, Pkg", PluginStage.BeforeSave)];
        private static readonly PluginBinding[] s_custChain =
            [new("Cust.CreditLimit, Cust", PluginStage.BeforeSave)];
        private static readonly PluginBinding[] s_concatenated =
            [.. s_pkgChain, .. s_custChain];
        private static readonly PluginBinding[] s_pkgAuditOnly =
            [new("Pkg.Audit, Pkg", PluginStage.AfterSave)];
        private static readonly PluginBinding[] s_custDedupeOnly =
            [new("Cust.Dedupe, Cust", PluginStage.BeforeSave)];

        // ---- Language text: per key ----

        [Fact]
        [DisplayName("Text: takes the customization value when the customization has the key")]
        public void TryGetLangText_CustomizeHasKey_ReturnsCustomizeValue()
        {
            var cust = Resource(("OK", "送出"));
            var @base = Resource(("OK", "確定"), ("Cancel", "取消"));

            Assert.True(CustomizeOverlay.TryGetLangText(cust, @base, "OK", out var text));
            Assert.Equal("送出", text);
        }

        [Fact]
        [DisplayName("Text: falls back to the base value when the customization lacks the key")]
        public void TryGetLangText_CustomizeMissesKey_FallsBackToBase()
        {
            var cust = Resource(("OK", "送出"));
            var @base = Resource(("OK", "確定"), ("Cancel", "取消"));

            Assert.True(CustomizeOverlay.TryGetLangText(cust, @base, "Cancel", out var text));
            Assert.Equal("取消", text);
        }

        [Fact]
        [DisplayName("Text: a key only the customization has is found too (added when the base lacks it)")]
        public void TryGetLangText_CustomizeOnlyKey_IsFound()
        {
            var cust = Resource(("OnlyInCustomize", "客製獨有"));
            var @base = Resource(("OK", "確定"));

            Assert.True(CustomizeOverlay.TryGetLangText(cust, @base, "OnlyInCustomize", out var text));
            Assert.Equal("客製獨有", text);
        }

        [Fact]
        [DisplayName("Text: a null customization behaves like the base alone")]
        public void TryGetLangText_NoCustomize_UsesBase()
        {
            Assert.True(CustomizeOverlay.TryGetLangText(null, Resource(("OK", "確定")), "OK", out var text));
            Assert.Equal("確定", text);
        }

        [Fact]
        [DisplayName("Text: a null base still returns the customization value")]
        public void TryGetLangText_NoBase_UsesCustomize()
        {
            Assert.True(CustomizeOverlay.TryGetLangText(Resource(("OK", "送出")), null, "OK", out var text));
            Assert.Equal("送出", text);
        }

        [Fact]
        [DisplayName("Text: returns false with an empty text when neither layer has the key")]
        public void TryGetLangText_BothMiss_ReturnsFalse()
        {
            Assert.False(CustomizeOverlay.TryGetLangText(Resource(), Resource(), "Nope", out var text));
            Assert.Equal(string.Empty, text);
        }

        [Fact]
        [DisplayName("Text: returns false without throwing when both layers are null")]
        public void TryGetLangText_BothNull_ReturnsFalse()
        {
            Assert.False(CustomizeOverlay.TryGetLangText(null, null, "Nope", out var text));
            Assert.Equal(string.Empty, text);
        }

        // ---- Language enum: replaced as a whole ----

        [Fact]
        [DisplayName("Enum: a customization enum with the same name replaces the whole set, and base-only entries are dropped")]
        public void GetLangEnum_CustomizeHasEnum_ReplacesWholeSet()
        {
            var cust = ResourceWithEnum("Gender", ("M", "先生"));
            var @base = ResourceWithEnum("Gender", ("M", "男"), ("F", "女"));

            var result = CustomizeOverlay.GetLangEnum(cust, @base, "Gender");

            Assert.NotNull(result);
            Assert.Single(result!.Entries);
            Assert.Equal("先生", result.GetText("M"));
            Assert.Null(result.GetText("F"));
        }

        [Fact]
        [DisplayName("Enum: falls back to the whole base set when the customization lacks the enum")]
        public void GetLangEnum_CustomizeMissesEnum_FallsBackToBase()
        {
            var cust = Resource(("OK", "送出"));
            var @base = ResourceWithEnum("Gender", ("M", "男"));

            var result = CustomizeOverlay.GetLangEnum(cust, @base, "Gender");

            Assert.NotNull(result);
            Assert.Equal("男", result!.GetText("M"));
        }

        [Fact]
        [DisplayName("Enum: returns null when neither layer has it")]
        public void GetLangEnum_BothMiss_ReturnsNull()
        {
            Assert.Null(CustomizeOverlay.GetLangEnum(null, null, "Gender"));
        }

        // ---- ProgramSettings: per progId ----

        [Fact]
        [DisplayName("ProgramItem: takes the customization item when the customization has the progId")]
        public void FindProgramItem_CustomizeHasProgId_ReturnsCustomizeItem()
        {
            var cust = Settings(("P001", "Cust.Bo"));
            var @base = Settings(("P001", "Base.Bo"), ("P002", "Base.Bo2"));

            Assert.Equal("Cust.Bo", CustomizeOverlay.FindProgramItem(cust, @base, "P001")!.BusinessObject);
        }

        [Fact]
        [DisplayName("ProgramItem: falls back to the base item when the customization lacks the progId (per progId, not per file)")]
        public void FindProgramItem_CustomizeMissesProgId_FallsBackToBase()
        {
            var cust = Settings(("P001", "Cust.Bo"));
            var @base = Settings(("P001", "Base.Bo"), ("P002", "Base.Bo2"));

            Assert.Equal("Base.Bo2", CustomizeOverlay.FindProgramItem(cust, @base, "P002")!.BusinessObject);
        }

        [Fact]
        [DisplayName("ProgramItem: returns null when neither layer has the progId or both are null")]
        public void FindProgramItem_BothMiss_ReturnsNull()
        {
            Assert.Null(CustomizeOverlay.FindProgramItem(Settings(), Settings(), "P999"));
            Assert.Null(CustomizeOverlay.FindProgramItem(null, null, "P001"));
        }

        [Fact]
        [DisplayName("ProgramItem: Repository comes from the base when the customization sets only BusinessObject")]
        public void FindProgramItem_CustomizeOmitsRepository_InheritsBaseRepository()
        {
            var cust = Settings(("Order", "Tenant.OrderBO, Tenant"));
            var @base = new ProgramSettings();
            @base.Items!.Add(new ProgramItem("Order", "訂單")
            {
                BusinessObject = "Pkg.OrderBO, Pkg",
                Repository = "Pkg.OrderRepository, Pkg",
            });

            var merged = CustomizeOverlay.FindProgramItem(cust, @base, "Order")!;

            Assert.Equal("Tenant.OrderBO, Tenant", merged.BusinessObject);
            Assert.Equal("Pkg.OrderRepository, Pkg", merged.Repository);
        }

        [Fact]
        [DisplayName("ProgramItem: BusinessObject comes from the base when the customization sets only Repository")]
        public void FindProgramItem_CustomizeOmitsBusinessObject_InheritsBaseBusinessObject()
        {
            var cust = new ProgramSettings();
            cust.Items!.Add(new ProgramItem("Order", string.Empty)
            {
                Repository = "Tenant.OrderRepository, Tenant",
            });
            var @base = new ProgramSettings();
            @base.Items!.Add(new ProgramItem("Order", "訂單")
            {
                BusinessObject = "Pkg.OrderBO, Pkg",
                Repository = "Pkg.OrderRepository, Pkg",
            });

            var merged = CustomizeOverlay.FindProgramItem(cust, @base, "Order")!;

            Assert.Equal("Pkg.OrderBO, Pkg", merged.BusinessObject);
            Assert.Equal("Tenant.OrderRepository, Tenant", merged.Repository);
            Assert.Equal("訂單", merged.DisplayName);
        }

        [Fact]
        [DisplayName("ProgramItem: merging produces a new instance and mutates neither layer's cached instance")]
        public void FindProgramItem_BothLayersDeclare_ReturnsNewInstanceWithoutMutatingEither()
        {
            var cust = Settings(("Order", "Tenant.OrderBO, Tenant"));
            var @base = new ProgramSettings();
            @base.Items!.Add(new ProgramItem("Order", "訂單")
            {
                BusinessObject = "Pkg.OrderBO, Pkg",
                Repository = "Pkg.OrderRepository, Pkg",
            });

            var merged = CustomizeOverlay.FindProgramItem(cust, @base, "Order")!;

            Assert.NotSame(cust.Items!["Order"], merged);
            Assert.NotSame(@base.Items!["Order"], merged);
            Assert.Equal(string.Empty, cust.Items!["Order"].Repository);
            Assert.Equal("Pkg.OrderBO, Pkg", @base.Items!["Order"].BusinessObject);
        }

        [Fact]
        [DisplayName("ProgramItem: returns that layer's instance directly when only one layer declares it, with no extra allocation")]
        public void FindProgramItem_SingleLayerDeclares_ReturnsThatInstance()
        {
            var cust = Settings(("Order", "Tenant.OrderBO, Tenant"));
            var @base = Settings(("Customer", "Pkg.CustomerBO, Pkg"));

            Assert.Same(cust.Items!["Order"], CustomizeOverlay.FindProgramItem(cust, @base, "Order"));
            Assert.Same(@base.Items!["Customer"], CustomizeOverlay.FindProgramItem(cust, @base, "Customer"));
        }

        [Fact]
        [DisplayName("ProgramItem: every writable property takes part in the field-level merge (a new property not wired in turns this red)")]
        public void FindProgramItem_EveryWritableProperty_TakesPartInTheMerge()
        {
            var properties = MergedProgramItemProperties();
            Assert.NotEmpty(properties);

            foreach (var property in properties)
            {
                // Every base property has a value; the customization sets only the one under test.
                var baseItem = new ProgramItem { ProgId = "Order" };
                foreach (var other in properties)
                    other.SetValue(baseItem, LayerValue(other, customize: false));

                var customizeItem = new ProgramItem { ProgId = "Order" };
                property.SetValue(customizeItem, LayerValue(property, customize: true));

                var cust = new ProgramSettings();
                cust.Items!.Add(customizeItem);
                var @base = new ProgramSettings();
                @base.Items!.Add(baseItem);

                var merged = CustomizeOverlay.FindProgramItem(cust, @base, "Order")!;

                Assert.Equal(LayerValue(property, customize: true), property.GetValue(merged));
                foreach (var other in properties.Where(p => p.Name != property.Name))
                    Assert.Equal(LayerValue(other, customize: false), other.GetValue(merged));
            }
        }

        /// <summary>
        /// The writable properties a merged <see cref="ProgramItem"/> must carry, i.e. every one except the identity
        /// the two layers share and the runtime-only <c>Tag</c>.
        /// </summary>
        private static PropertyInfo[] MergedProgramItemProperties()
            => typeof(ProgramItem)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0)
                .Where(p => p.Name is not (nameof(ProgramItem.ProgId) or nameof(ProgramItem.Key) or nameof(ProgramItem.Tag)))
                .ToArray();

        /// <summary>
        /// A declared value for one layer, different between the two layers. A property of a type this does not know
        /// fails the test, so a new property cannot slip past the merge check.
        /// </summary>
        private static object LayerValue(PropertyInfo property, bool customize)
        {
            if (property.PropertyType == typeof(string)) { return $"{(customize ? "cust" : "base")}-{property.Name}"; }
            if (property.PropertyType == typeof(PermissionActions))
            {
                return customize ? PermissionActions.Delete : PermissionActions.Read;
            }
            throw new InvalidOperationException(
                $"ProgramItem.{property.Name} is a {property.PropertyType.Name}; give LayerValue a value for it.");
        }

        // ---- PluginSettings: concatenated per progId ----

        [Fact]
        [DisplayName("Plugin: concatenates both layers when both declare it, base first and customization last")]
        public void GetPluginBindings_BothLayers_ConcatenatesBaseThenCustomize()
        {
            var @base = Plugins(("Order", s_pkgChain));
            var cust = Plugins(("Order", s_custChain));

            Assert.Equal(s_concatenated, CustomizeOverlay.GetPluginBindings(cust, @base, "Order"));
        }

        [Fact]
        [DisplayName("Plugin: returns that layer's chain when only one layer declares it")]
        public void GetPluginBindings_SingleLayer_ReturnsThatChain()
        {
            var @base = Plugins(("Order", s_pkgAuditOnly));
            var cust = Plugins(("Customer", s_custDedupeOnly));

            Assert.Equal(s_pkgAuditOnly, CustomizeOverlay.GetPluginBindings(cust, @base, "Order"));
            Assert.Equal(s_custDedupeOnly, CustomizeOverlay.GetPluginBindings(cust, @base, "Customer"));
        }

        [Fact]
        [DisplayName("Plugin: returns an empty collection when neither layer has the progId or both are null")]
        public void GetPluginBindings_BothMiss_ReturnsEmpty()
        {
            Assert.Empty(CustomizeOverlay.GetPluginBindings(Plugins(), Plugins(), "Nope"));
            Assert.Empty(CustomizeOverlay.GetPluginBindings(null, null, "Order"));
        }

        [Fact]
        [DisplayName("Plugin: a customization cannot disable a base plugin (there is no tombstone, concatenation is the only semantics)")]
        public void GetPluginBindings_CustomizeCannotSuppressBase()
        {
            var @base = Plugins(("Order", s_pkgAuditOnly));
            var cust = Plugins(("Order", []));

            // The customization declares the progId with an empty chain, and the base plugin is still there.
            Assert.Equal(s_pkgAuditOnly, CustomizeOverlay.GetPluginBindings(cust, @base, "Order"));
        }

        // ---- FormLayout: replaced as a whole file ----

        [Fact]
        [DisplayName("FormLayout: an existing customization replaces the whole file")]
        public void PickFormLayout_CustomizeExists_WinsOutright()
        {
            var cust = new FormLayout { LayoutId = "Employee", Caption = "客製" };
            var @base = new FormLayout { LayoutId = "Employee", Caption = "套裝" };

            Assert.Same(cust, CustomizeOverlay.PickFormLayout(cust, @base));
        }

        [Fact]
        [DisplayName("FormLayout: returns the base when there is no customization, and null when neither exists (the caller generates one instead)")]
        public void PickFormLayout_FallsBackThenNull()
        {
            var @base = new FormLayout { LayoutId = "Employee" };

            Assert.Same(@base, CustomizeOverlay.PickFormLayout(null, @base));
            Assert.Null(CustomizeOverlay.PickFormLayout(null, null));
        }

        [Fact]
        [DisplayName("MenuSettings: an existing customization replaces the whole base (no per-node merge)")]
        public void PickMenuSettings_CustomizeExists_WinsOutright()
        {
            var cust = new MenuSettings();
            cust.Items!.AddEntry("tenant", "Order", "客製選單");
            var @base = new MenuSettings();
            @base.Items!.AddEntry("standard", "Order", "套裝選單");

            Assert.Same(cust, CustomizeOverlay.PickMenuSettings(cust, @base));
        }

        [Fact]
        [DisplayName("MenuSettings: returns the base when there is no customization, and null when neither exists")]
        public void PickMenuSettings_FallsBackThenNull()
        {
            var @base = new MenuSettings();

            Assert.Same(@base, CustomizeOverlay.PickMenuSettings(null, @base));
            Assert.Null(CustomizeOverlay.PickMenuSettings(null, null));
        }

        [Fact]
        [DisplayName("ProgramSettings: the flat registry still overlays per progId, and undeclared progIds fall back to the base")]
        public void FindProgramItem_FlatRegistry_OverlaysPerProgId()
        {
            var cust = Settings(("Order", "Tenant.OrderBO, Tenant"));
            var @base = Settings(("Order", "Pkg.OrderBO, Pkg"), ("Customer", "Pkg.CustomerBO, Pkg"));

            Assert.Equal("Tenant.OrderBO, Tenant",
                CustomizeOverlay.FindProgramItem(cust, @base, "Order")!.BusinessObject);
            Assert.Equal("Pkg.CustomerBO, Pkg",
                CustomizeOverlay.FindProgramItem(cust, @base, "Customer")!.BusinessObject);
            Assert.Null(CustomizeOverlay.FindProgramItem(cust, @base, "Nope"));
        }

        // ---- Fixtures ----

        private static LanguageResource Resource(params (string Key, string Value)[] items)
        {
            var resource = new LanguageResource { Namespace = "Common", Lang = "zh-TW" };
            foreach (var (key, value) in items)
                resource.Items.Add(key, value);
            return resource;
        }

        private static LanguageResource ResourceWithEnum(string enumName, params (string Code, string Text)[] entries)
        {
            var resource = Resource();
            var langEnum = new LanguageEnum { Name = enumName };
            foreach (var (code, text) in entries)
                langEnum.Entries.Add(code, text);
            resource.Enums.Add(langEnum);
            return resource;
        }

        private static PluginSettings Plugins(params (string ProgId, PluginBinding[] Bindings)[] items)
        {
            var settings = new PluginSettings();
            foreach (var (progId, bindings) in items)
            {
                var program = settings.Items!.Add(progId);
                foreach (var binding in bindings)
                    program.Plugins!.Add(binding.Type, binding.Stage);
            }
            return settings;
        }

        private static ProgramSettings Settings(params (string ProgId, string BusinessObject)[] items)
        {
            var settings = new ProgramSettings();
            foreach (var (progId, bo) in items)
                settings.Items!.Add(progId, progId).BusinessObject = bo;
            return settings;
        }
    }
}
