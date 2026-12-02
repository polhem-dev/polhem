using System.ComponentModel;
using System.Reflection;
using Polhem.Api.Server.Dispatch;
using Polhem.Definition.Attributes;
using Polhem.Definition.Security;
using Polhem.JsonRpc.Server;

namespace Polhem.Api.Server.UnitTests.Dispatch
{
    /// <summary>
    /// Which business-object methods <see cref="PolhemMethodPolicy"/> lets an action name reach.
    /// </summary>
    public class PolhemMethodPolicyTests
    {
        private static bool IsCallable(string name)
            => new PolhemMethodPolicy().IsCallable(typeof(SampleObject).GetMethod(name, BindingFlags.Public | BindingFlags.Instance)!);

        [Fact]
        [DisplayName("A method with one parameter that declares its access is callable")]
        public void IsCallable_DeclaredOneParameter_ReturnsTrue()
        {
            Assert.True(IsCallable(nameof(SampleObject.Get)));
        }

        [Fact]
        [DisplayName("A method with one parameter that declares no access is not callable")]
        public void IsCallable_UndeclaredOneParameter_ReturnsFalse()
        {
            Assert.False(IsCallable(nameof(SampleObject.Undeclared)));
        }

        [Theory]
        [DisplayName("A streaming method is not callable, whether it declares its access itself or through its class")]
        [InlineData(typeof(SampleObject), nameof(SampleObject.StreamDeclared))]
        [InlineData(typeof(DeclaredClassObject), nameof(DeclaredClassObject.Stream))]
        public void IsCallable_StreamingMethod_ReturnsFalse(Type type, string name)
        {
            var method = type.GetMethod(name, BindingFlags.Public | BindingFlags.Instance)!;

            Assert.True(JsonRpcMethod.IsResolvableAction(method));
            Assert.False(new PolhemMethodPolicy().IsCallable(method));
        }

        public sealed record SampleArgs(int Value);

        public sealed record SampleItem(int Value);

        public sealed class SampleObject
        {
            public int Offset { get; set; }

            [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated)]
            public int Get(SampleArgs args) => args.Value + Offset;

            public int Undeclared(SampleArgs args) => args.Value + Offset;

            [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated)]
            public Task<int> StreamDeclared(SampleArgs args, IJsonRpcStream<SampleItem> items) => Task.FromResult(args.Value + Offset);
        }

        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated)]
        public sealed class DeclaredClassObject
        {
            public int Offset { get; set; }

            public Task<int> Stream(SampleArgs args, IJsonRpcStream<SampleItem> items) => Task.FromResult(args.Value + Offset);
        }
    }
}
