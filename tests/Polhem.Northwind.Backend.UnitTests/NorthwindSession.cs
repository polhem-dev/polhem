using System.Data;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Business.Form;
using Polhem.Business.System;
using Polhem.Core;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Storage;

namespace Polhem.Northwind.Backend.UnitTests
{
    /// <summary>
    /// What a test does with the seeded demo: seeding it, signing in for real, and calling a form as a remote caller.
    /// </summary>
    internal sealed class NorthwindSession(IServiceProvider services)
    {
        public void Seed()
            => NorthwindSchemaSeeder.EnsureSchemaAndSeed(
                services.GetRequiredService<IDefineAccess>(),
                services.GetRequiredService<IDbConnectionManager>(),
                services.GetRequiredService<IDbAccessFactory>());

        public Guid SignIn(string companyId, string userId)
            => ((SystemBusinessObject)Factory.CreateBusinessObject(Guid.Empty, SysProgIds.System, isLocalCall: true)).Login(
                new LoginArgs { CompanyId = companyId, UserId = userId, Password = NorthwindCredentials.Password }).AccessToken;

        public FormBusinessObject Form(Guid accessToken, string progId)
            => (FormBusinessObject)Factory.CreateBusinessObject(accessToken, progId, isLocalCall: false);

        public DataTable List(Guid accessToken, string progId)
            => Form(accessToken, progId).GetList(new GetListArgs()).Table!;

        public DataSet Load(Guid accessToken, string progId, Guid rowId)
        {
            var dataSet = Form(accessToken, progId).GetData(new GetDataArgs { RowId = rowId }).DataSet!;
            dataSet.AcceptChanges();
            return dataSet;
        }

        public void Execute(string sql, params object[] values)
            => Db.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));

        public object? Scalar(string sql, params object[] values)
            => Db.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, values)).Scalar;

        public Guid RowId(string companyId, string table, string sysId)
            => ValueUtilities.CGuid(Scalar(
                $"SELECT sys_rowid FROM {table} WHERE sys_company_id = {{0}} AND sys_id = {{1}}", companyId, sysId) ?? Guid.Empty);

        // Every category of the demo names the same SQLite file.
        private DbAccess Db => services.GetRequiredService<IDbAccessFactory>().Create(NorthwindCredentials.CompanyDatabaseId);

        private IBusinessObjectFactory Factory => services.GetRequiredService<IBusinessObjectFactory>();
    }
}
