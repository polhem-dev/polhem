using System.ComponentModel;
using Polhem.Definition.Identity;
using Polhem.Definition.Organization;
using Polhem.Business.Session;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.Form;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.UnitTests.Session
{
    /// <summary>
    /// Tests of how <c>EmployeeContextResolver.Resolve</c> looks up the employee of an account, isolated with a fake
    /// employee repository: a matching employee, no matching employee, no account, and an employee without a department.
    /// </summary>
    public class EmployeeContextResolverTests
    {
        private const string DbId = "company_x";

        private static readonly Guid s_userRowId = Guid.NewGuid();
        private static readonly Guid s_employeeRowId = Guid.NewGuid();
        private static readonly Guid s_deptRowId = Guid.NewGuid();

        private static EmployeeContextResolver Create(EmployeeRow? employee)
            => new(new FakeRepositoryFactory(employee));

        [Fact]
        [DisplayName("Resolve returns the full context (user, employee, department) when a matching employee exists")]
        public void Resolve_WithEmployee_ReturnsFullContext()
        {
            var employee = new EmployeeRow(s_employeeRowId, "E001", "Alice", s_deptRowId, s_userRowId);
            var resolver = Create(employee);

            var ctx = resolver.Resolve(s_userRowId, DbId, "c001");

            Assert.Equal(s_userRowId, ctx.UserRowId);
            Assert.Equal(s_employeeRowId, ctx.EmployeeRowId);
            Assert.Equal(s_deptRowId, ctx.DeptRowId);
        }

        [Fact]
        [DisplayName("Resolve returns the user rowid with an empty employee and department when the user has no matching employee")]
        public void Resolve_NoEmployee_ReturnsUserOnly()
        {
            var resolver = Create(employee: null);

            var ctx = resolver.Resolve(s_userRowId, DbId, "c001");

            Assert.Equal(s_userRowId, ctx.UserRowId);
            Assert.Equal(Guid.Empty, ctx.EmployeeRowId);
            Assert.Equal(Guid.Empty, ctx.DeptRowId);
        }

        [Fact]
        [DisplayName("Resolve returns an empty context for an empty account row id without looking up the employee")]
        public void Resolve_EmptyUserRowId_ReturnsEmpty()
        {
            // The factory throws for the employee repository, so a lookup would fail the test.
            var resolver = new EmployeeContextResolver(new FakeRepositoryFactory(null, employeeLookupAllowed: false));

            var ctx = resolver.Resolve(Guid.Empty, DbId, "c001");

            Assert.Equal(EmployeeContext.Empty, ctx);
        }

        [Fact]
        [DisplayName("Resolve returns an empty department when the employee has no department")]
        public void Resolve_EmployeeWithoutDept_ReturnsEmptyDept()
        {
            var employee = new EmployeeRow(s_employeeRowId, "E001", "Alice", Guid.Empty, s_userRowId);
            var resolver = Create(employee);

            var ctx = resolver.Resolve(s_userRowId, DbId, "c001");

            Assert.Equal(s_userRowId, ctx.UserRowId);
            Assert.Equal(s_employeeRowId, ctx.EmployeeRowId);
            Assert.Equal(Guid.Empty, ctx.DeptRowId);
        }

        /// <summary>
        /// Answers only the employee repository <c>EmployeeContextResolver</c> uses and throws for everything else,
        /// so any unexpected repository access shows up immediately in a test.
        /// </summary>
        private sealed class FakeRepositoryFactory : IRepositoryFactory
        {
            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope) where T : class, IDataFormRepository => CreateFormRepository<T>(accessToken, progId);

            private readonly EmployeeRow? _employee;
            private readonly bool _employeeLookupAllowed;

            public FakeRepositoryFactory(EmployeeRow? employee, bool employeeLookupAllowed = true)
            {
                _employee = employee;
                _employeeLookupAllowed = employeeLookupAllowed;
            }

            public T Create<T>(Guid accessToken = default) where T : class
            {
                if (_employeeLookupAllowed && typeof(T) == typeof(IEmployeeRepository)) { return (T)(object)new FakeEmployeeRepository(_employee); }
                throw new NotSupportedException(typeof(T).FullName);
            }

            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository
                => throw new NotSupportedException();
        }

        private sealed class FakeEmployeeRepository : IEmployeeRepository
        {
            private readonly EmployeeRow? _employee;
            public FakeEmployeeRepository(EmployeeRow? employee) { _employee = employee; }
            public EmployeeRow? GetByUserRowId(string databaseId, string companyId, Guid userRowId) => _employee;
            public IReadOnlyList<Guid> ListRowIdsByUser(string databaseId, string companyId, Guid userRowId) => throw new NotSupportedException();
        }
    }
}
