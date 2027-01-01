using Polhem.Web.Blazor.Shell;

namespace Polhem.Web.Blazor.BehaviorTests
{
    /// <summary>Keeps an external sign-in in memory, as a browser tab would.</summary>
    internal sealed class FakeExternalSignInStore : IShellExternalSignInStore
    {
        public ShellExternalSignIn? SignIn { get; set; }

        public Task SaveAsync(ShellExternalSignIn signIn)
        {
            SignIn = signIn;
            return Task.CompletedTask;
        }

        public Task<ShellExternalSignIn?> TakeAsync()
        {
            var signIn = SignIn;
            SignIn = null;
            return Task.FromResult(signIn);
        }
    }
}
