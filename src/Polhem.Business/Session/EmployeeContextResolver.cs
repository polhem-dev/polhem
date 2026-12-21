using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.Session
{
    /// <summary>
    /// Default <see cref="IEmployeeContextResolver"/>: reads the <c>st_employee</c> linked to the account (and its
    /// department) from the company database. No caching: invoked once per sign-in or session rebuild, and the result
    /// is snapshotted onto the session so per-request scope filtering stays zero-DB.
    /// </summary>
    /// <remarks>
    /// Repositories come from <see cref="IRepositoryFactory"/> per call rather than being
    /// injected one by one, so adding a framework repository never widens this constructor.
    /// <para>
    /// The employee lookup takes the company database as an argument rather than routing from an
    /// access token: this runs while the session is being established, before the session can name a
    /// company.
    /// </para>
    /// </remarks>
    public sealed class EmployeeContextResolver : IEmployeeContextResolver
    {
        private readonly IRepositoryFactory _repositoryFactory;

        /// <summary>
        /// Initializes a new <see cref="EmployeeContextResolver"/>.
        /// </summary>
        /// <param name="repositoryFactory">Factory that builds framework repositories on demand.</param>
        public EmployeeContextResolver(IRepositoryFactory repositoryFactory)
        {
            _repositoryFactory = repositoryFactory ?? throw new ArgumentNullException(nameof(repositoryFactory));
        }

        /// <inheritdoc/>
        public EmployeeContext Resolve(Guid userRowId, string databaseId, string companyId)
        {
            if (userRowId == Guid.Empty) { return EmployeeContext.Empty; }

            var employee = _repositoryFactory.Create<IEmployeeRepository>().GetByUserRowId(databaseId, companyId, userRowId);
            if (employee == null) { return new EmployeeContext(userRowId, Guid.Empty, Guid.Empty); }

            return new EmployeeContext(userRowId, employee.RowId, employee.DeptRowId);
        }
    }
}
