using System.ComponentModel;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Business.System;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Hosting.Database;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// Tests of <c>db operator</c> in <see cref="DatabaseCommandLine"/>: which system business object method each
    /// action calls, how the password is read, and that it is never echoed.
    /// </summary>
    public class DatabaseCommandLineOperatorTests
    {
        private const string Secret = "Operator-Pass-1";

        [Fact]
        [DisplayName("db operator add calls AddOperator as a local call with the id, the name and the prompted password")]
        public void TryRun_OperatorAdd_CallsAddOperator()
        {
            var (services, recorder) = CreateServices();
            var output = new StringWriter();

            var exitCode = DatabaseCommandLine.TryRun(services, ["db", "operator", "add", "--id", "ops1", "--name", "Ops"],
                output, _ => Secret, _ => null);

            Assert.Equal(DatabaseCommandLine.Success, exitCode);
            var args = Assert.IsType<AddOperatorArgs>(Assert.Single(recorder.Calls).Args);
            Assert.Equal(("ops1", "Ops", Secret), (args.OperatorId, args.OperatorName, args.Password));
            Assert.True(recorder.IsLocalCall);
            Assert.Equal(Guid.Empty, recorder.AccessToken);
            Assert.DoesNotContain(Secret, output.ToString(), StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("db operator reset reads the password from POLHEM_OPERATOR_PASSWORD without prompting")]
        public void TryRun_OperatorReset_UsesEnvironmentVariable()
        {
            var (services, recorder) = CreateServices();

            var exitCode = DatabaseCommandLine.TryRun(services, ["db", "operator", "reset", "--id", "ops1"], new StringWriter(),
                _ => throw new InvalidOperationException("must not prompt"),
                name => name == DatabaseCommandLine.OperatorPasswordVariable ? "From-Env-Pass" : null);

            Assert.Equal(DatabaseCommandLine.Success, exitCode);
            var args = Assert.IsType<ResetOperatorPasswordArgs>(Assert.Single(recorder.Calls).Args);
            Assert.Equal(("ops1", "From-Env-Pass"), (args.OperatorId, args.Password));
        }

        [Fact]
        [DisplayName("db operator disable calls DisableOperator and asks for no password")]
        public void TryRun_OperatorDisable_CallsDisableOperator()
        {
            var (services, recorder) = CreateServices();

            var exitCode = DatabaseCommandLine.TryRun(services, ["db", "operator", "disable", "--id", "ops1"], new StringWriter(),
                _ => throw new InvalidOperationException("must not prompt"), _ => null);

            Assert.Equal(DatabaseCommandLine.Success, exitCode);
            Assert.Equal("ops1", Assert.IsType<DisableOperatorArgs>(Assert.Single(recorder.Calls).Args).OperatorId);
        }

        [Theory]
        [InlineData("identities", typeof(GetOperatorIdentitiesArgs))]
        [InlineData("unlink", typeof(UnlinkOperatorIdentitiesArgs))]
        [DisplayName("db operator identities and unlink call their method with the id and ask for no password")]
        public void TryRun_OperatorIdentities_CallsMethod(string action, Type argsType)
        {
            var (services, recorder) = CreateServices();

            var exitCode = DatabaseCommandLine.TryRun(services, ["db", "operator", action, "--id", "ops1"], new StringWriter(),
                _ => throw new InvalidOperationException("must not prompt"), _ => null);

            Assert.Equal(DatabaseCommandLine.Success, exitCode);
            var args = Assert.Single(recorder.Calls).Args;
            Assert.IsType(argsType, args);
            Assert.Equal("ops1", argsType.GetProperty("OperatorId")!.GetValue(args));
        }

        [Fact]
        [DisplayName("db operator identities writes no control character of a name to the terminal")]
        public void TryRun_OperatorIdentities_RemovesControlCharacters()
        {
            var (services, recorder) = CreateServices();
            recorder.Result = new GetOperatorIdentitiesResult
            {
                Identities = [new OperatorIdentitySummary { DisplayName = "Pat\u001b[2J", Issuer = "https://login.example.com" }],
            };
            var output = new StringWriter();

            DatabaseCommandLine.TryRun(services, ["db", "operator", "identities", "--id", "ops1"], output, _ => null, _ => null);

            Assert.Contains("Pat", output.ToString(), StringComparison.Ordinal);
            Assert.DoesNotContain("\u001b", output.ToString(), StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("db", "operator")]
        [InlineData("db", "operator", "drop", "--id", "ops1")]
        [InlineData("db", "operator", "disable")]
        [InlineData("db", "operator", "add", "--id", "ops1", "--password", Secret)]
        [DisplayName("db operator without a known action, without --id or with --password is a usage error that calls nothing")]
        public void TryRun_OperatorBadCommandLine_IsUsageError(params string[] args)
        {
            var (services, recorder) = CreateServices();
            var output = new StringWriter();

            Assert.Equal(DatabaseCommandLine.UsageError, DatabaseCommandLine.TryRun(services, args, output, _ => Secret, _ => null));

            Assert.Empty(recorder.Calls);
            Assert.DoesNotContain(Secret, output.ToString(), StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("db operator reports a refusal of the business object as a failure")]
        public void TryRun_OperatorRefused_ReturnsFailure()
        {
            var (services, recorder) = CreateServices();
            recorder.Throw = new UserMessageException("Polhem.Operator.PasswordLength", "The password is too short.");
            var output = new StringWriter();

            var exitCode = DatabaseCommandLine.TryRun(services, ["db", "operator", "add", "--id", "ops1"], output, _ => Secret, _ => null);

            Assert.Equal(DatabaseCommandLine.Failure, exitCode);
            Assert.Contains("The password is too short.", output.ToString(), StringComparison.Ordinal);
        }

        private static (ServiceProvider Services, SystemRecorder Recorder) CreateServices()
        {
            var recorder = new SystemRecorder();
            var services = new ServiceCollection().AddSingleton<IBusinessObjectFactory>(new RecordingFactory(recorder)).BuildServiceProvider();
            return (services, recorder);
        }

        internal sealed class SystemRecorder
        {
            public List<(string Method, object? Args)> Calls { get; } = [];
            public bool IsLocalCall { get; set; }
            public Guid AccessToken { get; set; }
            public Exception? Throw { get; set; }
            public object? Result { get; set; }
        }

        private sealed class RecordingFactory(SystemRecorder recorder) : IBusinessObjectFactory
        {
            public object CreateBusinessObject(Guid accessToken, string progId, bool isLocalCall)
            {
                recorder.AccessToken = accessToken;
                recorder.IsLocalCall = isLocalCall;
                var proxy = DispatchProxy.Create<ISystemBusinessObject, RecordingProxy>();
                ((RecordingProxy)(object)proxy).Recorder = recorder;
                return proxy;
            }

            public object CreateBusinessObject(Guid accessToken, string progId, bool isLocalCall, SessionCompanyScope companyScope)
                => CreateBusinessObject(accessToken, progId, isLocalCall);
        }

        /// <summary>Records each call on the system business object and returns a new instance of its result type.</summary>
        public class RecordingProxy : DispatchProxy
        {
            internal SystemRecorder Recorder { get; set; } = null!;

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                if (Recorder.Throw is { } exception)
                    throw exception;
                Recorder.Calls.Add((targetMethod!.Name, args?.FirstOrDefault()));
                return Recorder.Result ?? Activator.CreateInstance(targetMethod.ReturnType);
            }
        }
    }
}
