using Polhem.Core;
using Polhem.Db;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Storage;
using Polhem.Repository.Abstractions;
using Polhem.Repository.Abstractions.AuditLog;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.Form;
using Polhem.Repository.Abstractions.System;
using Polhem.Repository.AuditLog;
using Polhem.Repository.Form;
using Polhem.Repository.System;
using Microsoft.Extensions.DependencyInjection;

namespace Polhem.Repository.Factories
{
    /// <summary>
    /// Default <see cref="IRepositoryFactory"/>: builds every repository, on both axes, from one
    /// shared <see cref="IRepositoryContext"/>.
    /// </summary>
    /// <remarks>
    /// Which type a progId is bound to is not decided here but by the
    /// <see cref="IRepositoryTypeResolver"/> this factory is given; the factory only builds it.
    /// </remarks>
    public class RepositoryFactory : IRepositoryFactory
    {
        private readonly RepositoryContext _ctx;
        private readonly IServiceProvider _services;
        private readonly IRepositoryTypeResolver _typeResolver;

        /// <summary>
        /// The framework axis, as data. These repositories have fixed types and no progId, so the
        /// mapping is a table rather than a method apiece — which is what stops this class growing
        /// one member per system table the way its predecessor did.
        /// </summary>
        private static readonly Dictionary<Type, Type> s_frameworkTypes = new()
        {
            [typeof(ISessionRepository)] = typeof(SessionRepository),
            [typeof(ICompanyRepository)] = typeof(CompanyRepository),
            [typeof(ITenantRepository)] = typeof(TenantRepository),
            [typeof(IApiKeyRepository)] = typeof(ApiKeyRepository),
            [typeof(IDatabaseRepository)] = typeof(DatabaseRepository),
            [typeof(IRolePermissionRepository)] = typeof(RolePermissionRepository),
            [typeof(IDepartmentRepository)] = typeof(DepartmentRepository),
            [typeof(IEmployeeRepository)] = typeof(EmployeeRepository),
            [typeof(ICompanyUserRepository)] = typeof(CompanyUserRepository),
            [typeof(ICompanyUserAccessRepository)] = typeof(CompanyUserAccessRepository),
            [typeof(ICompanyUserProjection)] = typeof(CompanyUserProjection),
            [typeof(IOperatorRepository)] = typeof(OperatorRepository),
            [typeof(IOperatorIdentityRepository)] = typeof(OperatorIdentityRepository),
            [typeof(IIdentityProviderRepository)] = typeof(IdentityProviderRepository),
            [typeof(IAuditRuleRepository)] = typeof(AuditRuleRepository),
            [typeof(IAuditLogRepository)] = typeof(AuditLogRepository),
            [typeof(IAuditLogWriteRepository)] = typeof(AuditLogWriteRepository),
            [typeof(IAdministratorSeedRepository)] = typeof(AdministratorSeedRepository),
            [typeof(ICompanyRowAssignmentRepository)] = typeof(CompanyRowAssignmentRepository),
            [typeof(IDetailRowLinkRepository)] = typeof(DetailRowLinkRepository),
            [typeof(IUserQueryRepository)] = typeof(UserQueryRepository),
        };

        /// <summary>
        /// Initializes a new <see cref="RepositoryFactory"/> for a host that does not poll the
        /// cross-process cache invalidation channel.
        /// </summary>
        /// <param name="services">The host service provider, used for the escape hatch and for injecting a custom repository's own dependencies.</param>
        /// <param name="defineAccess">The define access service.</param>
        /// <param name="dbAccessFactory">The database access factory.</param>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="router">Resolves a logical scope to a physical database id.</param>
        /// <param name="typeResolver">Decides which repository type a progId is bound to.</param>
        public RepositoryFactory(
            IServiceProvider services,
            IDefineAccess defineAccess,
            IDbAccessFactory dbAccessFactory,
            IDbConnectionManager connectionManager,
            IRepositoryDatabaseRouter router,
            IRepositoryTypeResolver typeResolver)
            : this(services, defineAccess, dbAccessFactory, connectionManager, router, typeResolver, cacheNotify: null)
        {
        }

        /// <summary>
        /// Initializes a new <see cref="RepositoryFactory"/>.
        /// </summary>
        /// <param name="services">The host service provider, used for the escape hatch and for injecting a custom repository's own dependencies.</param>
        /// <param name="defineAccess">The define access service.</param>
        /// <param name="dbAccessFactory">The database access factory.</param>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="router">Resolves a logical scope to a physical database id.</param>
        /// <param name="typeResolver">Decides which repository type a progId is bound to.</param>
        /// <param name="cacheNotify">Cross-process cache invalidation channel; <c>null</c> when the host does not poll it.</param>
        /// <remarks>
        /// <paramref name="typeResolver"/> is required rather than defaulting to a resolver that
        /// reads the base registry only. With such a default, a host that forgot to register a
        /// resolver would still start, and every tenant's repository override would be ignored
        /// without any request ever failing.
        /// </remarks>
        public RepositoryFactory(
            IServiceProvider services,
            IDefineAccess defineAccess,
            IDbAccessFactory dbAccessFactory,
            IDbConnectionManager connectionManager,
            IRepositoryDatabaseRouter router,
            IRepositoryTypeResolver typeResolver,
            ICacheNotifyService? cacheNotify)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _typeResolver = typeResolver ?? throw new ArgumentNullException(nameof(typeResolver));
            _ctx = new RepositoryContext
            {
                DefineAccess = defineAccess ?? throw new ArgumentNullException(nameof(defineAccess)),
                DbAccessFactory = dbAccessFactory ?? throw new ArgumentNullException(nameof(dbAccessFactory)),
                ConnectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager)),
                Router = router ?? throw new ArgumentNullException(nameof(router)),
                CacheNotify = cacheNotify,
                Services = services,
            };
        }

        /// <summary>Gets the context handed to every repository this factory builds.</summary>
        protected IRepositoryContext Context => _ctx;

        /// <inheritdoc/>
        public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(progId);

            var repository = CreateFormRepositoryCore(accessToken, progId);
            return AsRepository<T>(repository, progId);
        }

        /// <inheritdoc/>
        public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope)
            where T : class, IDataFormRepository
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(progId);
            ArgumentNullException.ThrowIfNull(companyScope);

            var repository = CreateFormRepositoryCore(accessToken, progId, companyScope);
            return AsRepository<T>(repository, progId);
        }

        private static T AsRepository<T>(IDataFormRepository repository, string progId) where T : class, IDataFormRepository
        {
            return repository as T
                ?? throw new InvalidOperationException(
                    $"The repository for progId '{progId}' is '{repository.GetType().FullName}', " +
                    $"which does not implement {typeof(T).FullName}.");
        }

        /// <summary>
        /// Builds the repository bound to a progId.
        /// </summary>
        /// <remarks>
        /// Overridable so a host can take over construction. A host that only wants to change
        /// which type a progId is bound to registers an <see cref="IRepositoryTypeResolver"/>
        /// instead and leaves this alone.
        /// </remarks>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">The program identifier.</param>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the resolver returns a type that does not derive from <see cref="DataFormRepository"/>.
        /// </exception>
        protected virtual IDataFormRepository CreateFormRepositoryCore(Guid accessToken, string progId)
            => BuildFormRepository(_ctx, _typeResolver.Resolve(accessToken, progId), accessToken, progId);

        /// <summary>
        /// Builds the repository bound to a progId for a request that has taken its snapshot of the session's
        /// company scope.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: a host that overrides <see cref="CreateFormRepositoryCore(Guid, string)"/> overrides this one
        /// too. The framework's business objects create their repositories through this overload, so an override of
        /// the other one alone no longer takes part in their requests.
        /// </remarks>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">The program identifier.</param>
        /// <param name="companyScope">The request's snapshot; see <see cref="IRepositoryContext.CompanyScope"/>.</param>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the resolver returns a type that does not derive from <see cref="DataFormRepository"/>.
        /// </exception>
        protected virtual IDataFormRepository CreateFormRepositoryCore(Guid accessToken, string progId, SessionCompanyScope companyScope)
            => BuildFormRepository(
                _ctx.WithCompanyScope(companyScope), _typeResolver.Resolve(companyScope.CustomizeId, progId), accessToken, progId);

        private IDataFormRepository BuildFormRepository(RepositoryContext ctx, Type type, Guid accessToken, string progId)
        {
            if (type == typeof(DataFormRepository))
                return new DataFormRepository(ctx, accessToken, progId);

            // The default resolver already refuses such a type with a message naming the registry
            // entry. This check is for every other resolver, which is the only place the contract
            // documented on IRepositoryTypeResolver is actually enforced.
            if (!typeof(DataFormRepository).IsAssignableFrom(type))
            {
                throw new InvalidOperationException(
                    $"{_typeResolver.GetType().FullName} resolved progId '{progId}' to '{type.FullName}', " +
                    $"which does not derive from {typeof(DataFormRepository).FullName}.");
            }

            return (IDataFormRepository)ActivatorUtilities.CreateInstance(_services, type, ctx, accessToken, progId);
        }

        /// <inheritdoc/>
        public T Create<T>(Guid accessToken = default) where T : class
        {
            if (!s_frameworkTypes.TryGetValue(typeof(T), out var implementation))
            {
                throw new NotSupportedException(
                    $"No framework repository is registered for {typeof(T).FullName}. " +
                    "Repositories bound to a progId are created through CreateFormRepository instead.");
            }

            return (T)ActivatorUtilities.CreateInstance(_services, implementation, _ctx, accessToken, string.Empty);
        }

        /// <summary>
        /// Maps a form schema's category to the logical database scope it means at runtime.
        /// </summary>
        /// <param name="categoryId">The <see cref="Polhem.Definition.Forms.FormSchema.CategoryId"/> value.</param>
        /// <exception cref="InvalidOperationException">Thrown when the category is not one the framework recognises.</exception>
        internal static DbScope ParseCategoryId(string categoryId)
            => categoryId switch
            {
                DbCategoryIds.Common => DbScope.Common,
                DbCategoryIds.Company => DbScope.Company,
                DbCategoryIds.Log => DbScope.Log,
                _ => throw new InvalidOperationException(
                    $"Unknown schema.CategoryId '{categoryId}'.")
            };

        /// <summary>
        /// Reads and validates the form schema a repository will be built against.
        /// </summary>
        /// <param name="defineAccess">The define access service.</param>
        /// <param name="progId">The program identifier.</param>
        internal static Definition.Forms.FormSchema LoadSchema(IDefineAccess defineAccess, string progId)
        {
            var schema = defineAccess.GetFormSchema(progId);
            if (StringUtilities.IsEmpty(schema.CategoryId))
            {
                throw new InvalidOperationException(
                    $"FormSchema '{progId}' does not specify a CategoryId; cannot resolve target database.");
            }
            return schema;
        }
    }
}
