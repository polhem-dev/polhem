using System.ComponentModel;
using Polhem.DefineEditor.Services;
using Polhem.DefineEditor.ViewModels;

namespace Polhem.DefineEditor.UnitTests
{
    /// <summary>
    /// How the preview engine stored in the user's settings is read back, including the names earlier
    /// versions wrote.
    /// </summary>
    public class PreviewEngineSettingTests
    {
        [Theory]
        [InlineData("Avalonia", FormLayoutPreviewEngine.Avalonia)]
        [InlineData("Mud", FormLayoutPreviewEngine.Mud)]
        [DisplayName("A stored engine name reads back as that engine")]
        public void ParsePreviewEngine_KnownName_ReturnsThatEngine(string name, FormLayoutPreviewEngine expected)
        {
            Assert.Equal(expected, DocumentViewModelFactory.ParsePreviewEngine(name));
        }

        [Theory]
        [InlineData("Web")]
        [InlineData("Fluent")]
        [DisplayName("The web engines of an older setting read as MudBlazor, the web preview there is now")]
        public void ParsePreviewEngine_LegacyWebEngine_ReturnsMud(string name)
        {
            Assert.Equal(FormLayoutPreviewEngine.Mud, DocumentViewModelFactory.ParsePreviewEngine(name));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Wasm")]
        [InlineData("7")]
        [DisplayName("A missing or unknown engine name falls back to the Avalonia preview")]
        public void ParsePreviewEngine_UnknownName_ReturnsAvalonia(string? name)
        {
            Assert.Equal(FormLayoutPreviewEngine.Avalonia, DocumentViewModelFactory.ParsePreviewEngine(name));
        }
    }
}
