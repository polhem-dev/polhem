using System.ComponentModel;
using Polhem.Api.Client.Connectors;
using Polhem.Api.Core.Messages.AuditLog;
using Polhem.Definition;

namespace Polhem.Api.Client.UnitTests
{
    /// <summary>
    /// Routing tests for the methods of <see cref="AuditLogApiConnector"/>.
    /// </summary>
    /// <remarks>
    /// These methods are thin wrappers, and the real risk is **a copy-paste routing error**: several share
    /// <c>AuditLogListResponse</c> and several share <c>AuditLogAggregateResponse</c>, so writing <c>GetDbAnomalyLog</c> as
    /// <c>GetApiAnomalyLog</c> returns data that looks perfectly reasonable, and neither the type system nor the
    /// round-trip tests notice. These tests pin down the <c>Method</c> sent (<c>progId.action</c>) for each one,
    /// and that the request object is passed on unchanged.
    /// </remarks>
    public class AuditLogApiConnectorRoutingTests
    {
        private static (AuditLogApiConnector Connector, FakeApiTransport Transport) Create(object resultValue)
        {
            // The connector asks for Encrypted by default but degrades to Encoded when not logged in (no transport
            // key). Answering in the same format lets the whole restore path run.
            var transport = new FakeApiTransport(call => FakeApiTransport.Answer(call, resultValue));
            var connector = new AuditLogApiConnector(TestClients.Fake(transport));
            return (connector, transport);
        }

        /// <summary>
        /// One row per method: the method name and the expected action.
        /// </summary>
        public static TheoryData<string, string> RoutedActions => new()
        {
            { nameof(AuditLogApiConnector.GetChangeLogAsync),          AuditLogActions.GetChangeLog },
            { nameof(AuditLogApiConnector.GetChangeDetailAsync),       AuditLogActions.GetChangeDetail },
            { nameof(AuditLogApiConnector.GetLoginLogAsync),           AuditLogActions.GetLoginLog },
            { nameof(AuditLogApiConnector.GetAccessLogAsync),          AuditLogActions.GetAccessLog },
            { nameof(AuditLogApiConnector.GetApiAnomalyLogAsync),      AuditLogActions.GetApiAnomalyLog },
            { nameof(AuditLogApiConnector.GetDbAnomalyLogAsync),       AuditLogActions.GetDbAnomalyLog },
            { nameof(AuditLogApiConnector.GetApiAnomalySummaryAsync),  AuditLogActions.GetApiAnomalySummary },
            { nameof(AuditLogApiConnector.GetDbAnomalySummaryAsync),   AuditLogActions.GetDbAnomalySummary },
            { nameof(AuditLogApiConnector.GetTopApiMethodsAsync),      AuditLogActions.GetTopApiMethods },
            { nameof(AuditLogApiConnector.GetCrossCompanyLoginLogAsync), AuditLogActions.GetCrossCompanyLoginLog },
            { nameof(AuditLogApiConnector.GetCrossCompanyApiAnomalyLogAsync), AuditLogActions.GetCrossCompanyApiAnomalyLog },
            { nameof(AuditLogApiConnector.GetAuditCompaniesAsync),     AuditLogActions.GetAuditCompanies },
        };

        [Theory]
        [MemberData(nameof(RoutedActions))]
        [DisplayName("Each method sends its own action with the AuditLog progId")]
        public async Task Method_RoutesToItsOwnAction(string methodName, string expectedAction)
        {
            var (transport, expectedRequestType) = await InvokeAsync(methodName);

            Assert.NotNull(transport.LastCall);
            Assert.Equal($"{SysProgIds.AuditLog}.{expectedAction}", transport.LastCall!.Method);

            // Also pin down the request type sent. Comparing only the action string would still pass a
            // copy-paste error with the right action but the wrong request type (several methods share one
            // response type, so the difference would not show).
            Assert.StartsWith(expectedRequestType.FullName!, transport.LastCall.Params.TypeName, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("The routed actions are all distinct (a duplicate is a direct sign of a copy-paste routing error)")]
        public void RoutedActions_AreAllDistinct()
        {
            var actions = RoutedActions.Select(row => (string)row[1]).ToList();

            Assert.Equal(actions.Count, actions.Distinct(StringComparer.Ordinal).Count());
        }

        [Fact]
        [DisplayName("GetChangeDetailAsync sends the request's sysRowId unchanged")]
        public async Task GetChangeDetailAsync_SendsSysRowId()
        {
            var (connector, transport) = Create(new GetChangeDetailResponse());
            var sysRowId = Guid.NewGuid();

            await connector.GetChangeDetailAsync(new GetChangeDetailRequest { SysRowId = sysRowId });

            // The payload was converted to Encoded before sending (`Value` is serialized into bytes), so restore
            // it before checking. This also shows the request really went onto the wire intact, not just its
            // type name.
            var sent = transport.LastCall!.SentValue<GetChangeDetailRequest>();
            Assert.Equal(sysRowId, sent.SysRowId);
        }

        /// <summary>
        /// Invokes the method by name and returns its transport. The response value is a new instance of the
        /// method's declared return type.
        /// </summary>
        private static async Task<(FakeApiTransport Transport, Type RequestType)> InvokeAsync(string methodName)
        {
            var method = typeof(AuditLogApiConnector).GetMethod(methodName)
                ?? throw new InvalidOperationException($"{methodName} not found.");
            var responseType = method.ReturnType.GetGenericArguments()[0];
            var (connector, transport) = Create(Activator.CreateInstance(responseType)!);

            // Every action method takes its request message followed by a cancellation token.
            var parameter = method.GetParameters()[0];
            var argument = Activator.CreateInstance(parameter.ParameterType)!;

            await (Task)method.Invoke(connector, [argument, CancellationToken.None])!;

            var requestType = parameter.ParameterType;
            return (transport, requestType);
        }
    }
}
