using System.ComponentModel;
using Polhem.Core.Security;
using Polhem.Definition.Security;

namespace Polhem.Definition.UnitTests.Security
{
    /// <summary>
    /// Tests for <see cref="FileMasterKeyProvider"/>.
    /// </summary>
    public class FileMasterKeyProviderTests
    {
        private static string TempKeyPath(string tag) => Path.Combine(Path.GetTempPath(), $"polhem-mk-{tag}-{Guid.NewGuid():N}.key");

        [Fact]
        [DisplayName("GetMasterKey returns the bytes of a file that holds valid Base64")]
        public void GetMasterKey_ValidFile_ReturnsBytes()
        {
            byte[] expected = AesCbcHmacKeyGenerator.GenerateCombinedKey();
            string filePath = TempKeyPath("ok");
            File.WriteAllText(filePath, Convert.ToBase64String(expected));
            try
            {
                Assert.Equal(expected, new FileMasterKeyProvider(filePath).GetMasterKey());
            }
            finally
            {
                File.Delete(filePath);
            }
        }

        [Fact]
        [DisplayName("GetMasterKey throws FileNotFoundException for a missing file when AutoCreate is off, and creates nothing")]
        public void GetMasterKey_MissingFileWithoutAutoCreate_ThrowsFileNotFound()
        {
            string filePath = TempKeyPath("missing");

            Assert.Throws<FileNotFoundException>(() => new FileMasterKeyProvider(filePath).GetMasterKey());
            Assert.False(File.Exists(filePath));
        }

        [Fact]
        [DisplayName("GetMasterKey with AutoCreate creates a missing file owner-only and returns the key it wrote")]
        public void GetMasterKey_MissingFileWithAutoCreate_CreatesOwnerOnlyFile()
        {
            string filePath = TempKeyPath("auto");
            try
            {
                byte[] result = new FileMasterKeyProvider(filePath, autoCreate: true).GetMasterKey();

                Assert.Equal(Convert.FromBase64String(File.ReadAllText(filePath)), result);
                if (!OperatingSystem.IsWindows())
                {
                    Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(filePath));
                }
            }
            finally
            {
                if (File.Exists(filePath)) File.Delete(filePath);
            }
        }

        [Fact]
        [DisplayName("GetMasterKey with AutoCreate reads an existing file instead of replacing it")]
        public void GetMasterKey_ExistingFileWithAutoCreate_ReturnsExistingKey()
        {
            byte[] expected = AesCbcHmacKeyGenerator.GenerateCombinedKey();
            string filePath = TempKeyPath("existing");
            File.WriteAllText(filePath, Convert.ToBase64String(expected));
            try
            {
                Assert.Equal(expected, new FileMasterKeyProvider(filePath, autoCreate: true).GetMasterKey());
            }
            finally
            {
                File.Delete(filePath);
            }
        }

        [Fact]
        [DisplayName("GetMasterKey throws InvalidOperationException naming the file when its content is not Base64")]
        public void GetMasterKey_InvalidBase64_ThrowsInvalidOperation()
        {
            string filePath = TempKeyPath("bad");
            File.WriteAllText(filePath, "@@not-base64@@");
            try
            {
                var ex = Assert.Throws<InvalidOperationException>(() => new FileMasterKeyProvider(filePath).GetMasterKey());
                Assert.IsType<FormatException>(ex.InnerException);
                Assert.Contains(filePath, ex.Message, StringComparison.Ordinal);
            }
            finally
            {
                File.Delete(filePath);
            }
        }

        [Fact]
        [DisplayName("GetMasterKey throws InvalidOperationException when the file is blank")]
        public void GetMasterKey_BlankFile_ThrowsInvalidOperation()
        {
            string filePath = TempKeyPath("empty");
            File.WriteAllText(filePath, "   ");
            try
            {
                Assert.Throws<InvalidOperationException>(() => new FileMasterKeyProvider(filePath).GetMasterKey());
            }
            finally
            {
                File.Delete(filePath);
            }
        }

        [Fact]
        [DisplayName("GetMasterKey with AutoCreate and a missing parent folder throws an IOException instead of creating the folder")]
        public void GetMasterKey_AutoCreateWithMissingParent_ThrowsIoException()
        {
            // Creating the file throws DirectoryNotFoundException (an IOException). Only an IOException raised because
            // another process created the file first is treated as a lost race; this one propagates.
            string filePath = Path.Combine(Path.GetTempPath(), $"polhem-missing-{Guid.NewGuid():N}", "file.key");

            var exception = Record.Exception(() => new FileMasterKeyProvider(filePath, autoCreate: true).GetMasterKey());

            Assert.IsType<IOException>(exception, exactMatch: false);
        }

        [Fact]
        [DisplayName("The constructor resolves a relative path to a full path")]
        public void Constructor_RelativePath_StoresFullPath()
        {
            var provider = new FileMasterKeyProvider("relative.key");

            Assert.Equal(Path.GetFullPath("relative.key"), provider.FilePath);
        }

        [Fact]
        [DisplayName("The constructor rejects a blank path")]
        public void Constructor_BlankPath_Throws()
        {
            Assert.Throws<ArgumentException>(() => new FileMasterKeyProvider("  "));
        }
    }
}
