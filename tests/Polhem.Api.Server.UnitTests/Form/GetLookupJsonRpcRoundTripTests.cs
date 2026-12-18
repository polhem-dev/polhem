using System.ComponentModel;
using System.Data;
using Polhem.Api.Core.Messages.Form;
using Polhem.Business;
using Polhem.Definition;
using Polhem.Definition.Filters;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Paging;
using Polhem.Definition.Sorting;
using Polhem.Definition.Storage;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.Form;
using Polhem.Tests.Shared;
using Polhem.Api.Server.UnitTests.Dispatch;

namespace Polhem.Api.Server.UnitTests.Form
{
    /// <summary>
    /// A round trip through the JSON-RPC dispatcher: dispatches <c>Employee.GetLookup</c> to
    /// <c>FormBusinessObject.GetLookup</c>, with a stub <c>IDataFormRepository</c> returning a known DataTable, and
    /// verifies the server-side lookup field set resolution (Employee declares no LookupFields, so the default
    /// <c>sys_rowid,sys_id,sys_name</c> applies), the OR Contains filter built from SearchText, and the default paging
    /// when no Paging is sent.
    /// </summary>
    public class GetLookupJsonRpcRoundTripTests : IClassFixture<PermittedTestFixture>
    {
        private readonly PolhemTestFixture _fx;

        public GetLookupJsonRpcRoundTripTests(PermittedTestFixture fx) { _fx = fx; }

        [Fact]
        [DisplayName("Employee.GetLookup through the JSON-RPC dispatcher queries with the default field set and returns the stub DataTable")]
        public async Task GetLookup_ThroughJsonRpc_UsesDefaultLookupFieldSet()
        {
            var table = new DataTable("Employee");
            table.Columns.Add("sys_rowid", typeof(Guid));
            table.Columns.Add("sys_id", typeof(string));
            table.Columns.Add("sys_name", typeof(string));
            table.Rows.Add(Guid.NewGuid(), "E001", "員工甲");

            var stubRepository = new StubDataFormRepository(table);
            var executor = CreateExecutor(stubRepository);

            var request = new TestRpcRequest
            {
                Method = $"Employee.{FormActions.GetLookup}",
                Params = new TestPayload
                {
                    Value = new GetLookupRequest { SearchText = "甲" },
                },
                Id = Guid.NewGuid().ToString(),
            };

            var response = await executor.ExecuteAsync(request);

            Assert.Null(response.Error);
            var result = Assert.IsType<GetLookupResponse>(response.Result!.Value);
            Assert.NotNull(result.Table);
            Assert.Single(result.Table!.Rows);
            Assert.Equal("E001", result.Table.Rows[0]["sys_id"]);

            // Server-resolved projection: default lookup set prefixed with sys_rowid.
            Assert.Equal("sys_rowid,sys_id,sys_name", stubRepository.LastSelectFields);

            // SearchText becomes an OR group of Contains over the string-typed lookup fields.
            var group = Assert.IsType<FilterGroup>(stubRepository.LastFilter);
            Assert.Equal(LogicalOperator.Or, group.Operator);
            Assert.Equal(2, group.Nodes.Count);
            var first = Assert.IsType<FilterCondition>(group.Nodes[0]);
            Assert.Equal("sys_id", first.FieldName);
            Assert.Equal(ComparisonOperator.Contains, first.Operator);
            Assert.Equal("甲", first.Value);
            var second = Assert.IsType<FilterCondition>(group.Nodes[1]);
            Assert.Equal("sys_name", second.FieldName);

            // Omitted paging falls back to the server default page size.
            Assert.NotNull(stubRepository.LastPaging);
            Assert.Equal(1, stubRepository.LastPaging!.Page);
            Assert.Equal(100, stubRepository.LastPaging.PageSize);
        }

        [Fact]
        [DisplayName("Employee.GetLookup passes explicit Paging through and builds no filter without SearchText")]
        public async Task GetLookup_ThroughJsonRpc_PreservesExplicitPaging()
        {
            var table = new DataTable("Employee");
            table.Columns.Add("sys_rowid", typeof(Guid));
            table.Columns.Add("sys_id", typeof(string));
            table.Columns.Add("sys_name", typeof(string));

            var stubRepository = new StubDataFormRepository(table);
            var executor = CreateExecutor(stubRepository);

            var request = new TestRpcRequest
            {
                Method = $"Employee.{FormActions.GetLookup}",
                Params = new TestPayload
                {
                    Value = new GetLookupRequest
                    {
                        Paging = new PagingOptions { Page = 3, PageSize = 20, IncludeTotalCount = true },
                    },
                },
                Id = Guid.NewGuid().ToString(),
            };

            var response = await executor.ExecuteAsync(request);

            Assert.Null(response.Error);
            Assert.Null(stubRepository.LastFilter);
            Assert.NotNull(stubRepository.LastPaging);
            Assert.Equal(3, stubRepository.LastPaging!.Page);
            Assert.Equal(20, stubRepository.LastPaging.PageSize);
            Assert.True(stubRepository.LastPaging.IncludeTotalCount);
        }

        private TestDispatcher CreateExecutor(IDataFormRepository stubRepository)
        {
            var stubFactory = new StubFormRepositoryFactory(stubRepository);
            var overrideServices = new TestOverrideServiceProvider(
                _fx.Provider,
                (typeof(IRepositoryFactory), stubFactory));

            var boFactory = new BusinessObjectFactory(
                overrideServices,
                _fx.GetRequiredService<IDefineAccess>(),
                _fx.GetRequiredService<ISessionInfoService>(),
                _fx.GetRequiredService<ILanguageService>(),
                _fx.GetRequiredService<IBoTypeResolver>());

            return new TestDispatcher(_fx.Provider, boFactory)
            {
                AccessToken = TestSessionFactory.CreateAccessToken(_fx),
                IsLocalCall = true,
            };
        }

        private sealed class StubFormRepositoryFactory : IRepositoryFactory
        {
            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope) where T : class, IDataFormRepository => CreateFormRepository<T>(accessToken, progId);

            private readonly IDataFormRepository _data;
            public StubFormRepositoryFactory(IDataFormRepository data) { _data = data; }
            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository => (T)_data;
            public T Create<T>(Guid accessToken = default) where T : class
                => throw new NotSupportedException();
        }

        private sealed class StubDataFormRepository : IDataFormRepository
        {
            private readonly DataTable _table;

            public StubDataFormRepository(DataTable table) { _table = table; }

            public string? LastSelectFields { get; private set; }
            public FilterNode? LastFilter { get; private set; }
            public PagingOptions? LastPaging { get; private set; }

            public DataFormListResult GetList(
                string selectFields,
                FilterNode? filter,
                SortFieldCollection? sortFields,
                PagingOptions? paging = null)
            {
                LastSelectFields = selectFields;
                LastFilter = filter;
                LastPaging = paging;
                return new DataFormListResult { Table = _table };
            }

            public DataSet GetNewData(string timeZoneId = "") => throw new NotSupportedException();

            public DataSet? GetData(Guid rowId, FilterNode? scopeFilter = null) => throw new NotSupportedException();

            public DataTable GetRowsByRowId(string tableName, string selectFields, IReadOnlyCollection<Guid> rowIds)
                => throw new NotSupportedException();

            public (DataSet? Refreshed, Dictionary<string, int> AffectedRows) Save(DataSet dataSet)
                => throw new NotSupportedException();

            public int Delete(Guid rowId, FilterNode? scopeFilter = null) => throw new NotSupportedException();

            public bool ExistsInScope(Guid rowId, FilterNode? scopeFilter) => true;
        }
    }
}
