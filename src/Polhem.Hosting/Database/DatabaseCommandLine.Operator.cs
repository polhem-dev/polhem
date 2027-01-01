using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Business;
using Polhem.Business.System;
using Polhem.Core.Exceptions;
using Polhem.Definition;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// The <c>db operator</c> half of <see cref="DatabaseCommandLine"/>. Split out for file size only.
    /// </summary>
    public static partial class DatabaseCommandLine
    {
        private static int RunOperator(
            IServiceProvider services, string[] options, TextWriter output,
            Func<string, string?> readSecret, Func<string, string?> getEnvironmentVariable)
        {
            var action = options.Length > 0 && !options[0].StartsWith("--", StringComparison.Ordinal) ? options[0] : string.Empty;
            options = options.Skip(action.Length == 0 ? 0 : 1).ToArray();
            if (action is not ("add" or "disable" or "reset" or "identities" or "unlink"))
                throw new ArgumentException(action.Length == 0
                    ? "db operator needs add, disable, reset, identities or unlink."
                    : $"Unknown command 'db operator {action}'.");

            var operatorId = TakeValue(ref options, "--id");
            var operatorName = action == "add" ? TakeValue(ref options, "--name") : null;
            RejectUnknown(options, OperatorPasswordVariable);
            if (string.IsNullOrWhiteSpace(operatorId))
                throw new ArgumentException("--id is required.");

            // Creating the business object here, without a session, acts as the host itself. A client could not do this:
            // the API requires an operator's session for these methods.
            var system = services.GetRequiredService<IBusinessObjectFactory>().CreateSystemBO(Guid.Empty, isLocalCall: true);
            try
            {
                RunOperatorAction(system, action, operatorId, operatorName, output, readSecret, getEnvironmentVariable);
            }
            catch (UserMessageException ex)
            {
                // A password of an unacceptable length: the message is meant for the person at the prompt.
                return WriteFailure(output, ex);
            }
            output.WriteLine(DoneText);
            return Success;
        }

        private static void RunOperatorAction(
            ISystemBusinessObject system, string action, string operatorId, string? operatorName, TextWriter output,
            Func<string, string?> readSecret, Func<string, string?> getEnvironmentVariable)
        {
            switch (action)
            {
                case "add":
                    system.AddOperator(new AddOperatorArgs
                    {
                        OperatorId = operatorId,
                        OperatorName = operatorName ?? string.Empty,
                        Password = ReadPassword(output, readSecret, getEnvironmentVariable, OperatorPasswordVariable, "Operator password: "),
                    });
                    output.WriteLine($"  operator {operatorId}: {CreatedText}");
                    break;
                case "disable":
                    system.DisableOperator(new DisableOperatorArgs { OperatorId = operatorId });
                    output.WriteLine($"  operator {operatorId}: disabled, its sessions ended");
                    break;
                case "identities":
                    var identities = system.GetOperatorIdentities(new GetOperatorIdentitiesArgs { OperatorId = operatorId }).Identities;
                    output.WriteLine($"  operator {operatorId}: {identities.Count} linked identity(ies)");
                    foreach (var identity in identities)
                    {
                        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                            $"    {WithoutControls(identity.DisplayName)} at {WithoutControls(identity.Issuer)}, last sign-in {identity.LastLoginAt:yyyy-MM-dd HH:mm} UTC"));
                    }
                    break;
                case "unlink":
                    int count = system.UnlinkOperatorIdentities(new UnlinkOperatorIdentitiesArgs { OperatorId = operatorId }).UnlinkedCount;
                    output.WriteLine($"  operator {operatorId}: {count} identity(ies) unlinked, its sessions ended");
                    break;
                default:
                    system.ResetOperatorPassword(new ResetOperatorPasswordArgs
                    {
                        OperatorId = operatorId,
                        Password = ReadPassword(output, readSecret, getEnvironmentVariable, OperatorPasswordVariable, "New operator password: "),
                    });
                    output.WriteLine($"  operator {operatorId}: password set, enabled, its sessions ended");
                    break;
            }
        }

        // The name comes from the identity provider, where the person may choose it: no escape sequence reaches the terminal.
        private static string WithoutControls(string text)
            => string.Concat(text.Select(character => char.IsControl(character) ? ' ' : character));
    }
}
