using System.Reflection;
using Polhem.Api.Server.Validator;
using Polhem.JsonRpc.Server;

namespace Polhem.Api.Server.Dispatch
{
    /// <summary>
    /// Admits a business-object method that takes one parameter when it, its base definition or its class carries
    /// <see cref="Polhem.Definition.Attributes.ApiAccessControlAttribute"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Whether the caller may use the method with the payload format it chose is checked later, by
    /// <see cref="PolhemAccessFilter"/>, which reads the format from the request's envelope.
    /// </para>
    /// <para>
    /// The dispatcher also resolves a streaming method, whose second parameter is an
    /// <see cref="IJsonRpcStream{T}"/>, and leaves the decision to this policy. The framework does not stream: its
    /// items would leave without <see cref="Polhem.Api.Core.Conversion.ApiOutputConverter"/>, which
    /// <see cref="PolhemPayloadFilter"/> applies to the return value only. So such a method is refused, whatever
    /// it declares.
    /// </para>
    /// </remarks>
    public sealed class PolhemMethodPolicy : IJsonRpcMethodPolicy
    {
        /// <inheritdoc/>
        public bool IsCallable(MethodInfo method)
        {
            ArgumentNullException.ThrowIfNull(method);
            return method.GetParameters().Length == 1 && ApiAccessValidator.FindAccessControl(method) != null;
        }
    }
}
