using System.Collections.Concurrent;
using Polhem.Definition.Filters;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Polhem.Tests.Shared
{
    /// <summary>
    /// Takes the permission checks out of a test that is not about them: every company, the empty one included, runs
    /// on models in which every registered form offers its actions, every action is granted, and no record scope
    /// applies.
    /// </summary>
    /// <remarks>
    /// A test class opts in on purpose, through <see cref="PermittedTestFixture"/>, <see cref="PermittedSharedDbFixture"/>
    /// or <see cref="Overrides"/>, so it shows that it skips the checks. The forms are the ones the fixture's
    /// <c>ProgramSettings.xml</c> registers, with the actions it declares; a form it does not register is admitted
    /// with <see cref="Admit"/> or the <c>extraProgIds</c> of <see cref="Overrides"/>. <see cref="TransientForm"/>
    /// admits its own form.
    /// </remarks>
    public static class PermitAllPermissions
    {
        private const PermissionActions CrudActions =
            PermissionActions.Create | PermissionActions.Read | PermissionActions.Update | PermissionActions.Delete;

        /// <summary>
        /// Gets the service overrides for <see cref="TestBusinessObjectContext.CreateWithOverrides"/>.
        /// </summary>
        /// <param name="fixture">The fixture whose definitions register the forms.</param>
        /// <param name="extraProgIds">Forms the definitions do not register, offering Create, Read, Update and
        /// Delete.</param>
        public static (Type ServiceType, object? Instance)[] Overrides(PolhemTestFixture fixture, params string[] extraProgIds)
        {
            ArgumentNullException.ThrowIfNull(fixture);
            return
            [
                (typeof(IPermissionModelService),
                    new PermittedModelService(fixture.GetRequiredService<IDefineAccess>(), extraProgIds)),
                (typeof(ICompanyAuthorizationService), new GrantAll()),
                (typeof(IScopeResolver), new NoScope()),
            ];
        }

        /// <summary>
        /// Gets a permission model service that registers the forms of <paramref name="defineAccess"/>'s
        /// <c>ProgramSettings.xml</c> and <paramref name="progIds"/>, for a permission test that supplies its own
        /// grants or scopes over forms the definitions do not register. A form named in <paramref name="progIds"/>
        /// offers Create, Read, Update and Delete and belongs to the model its FormSchema names, or to its own.
        /// </summary>
        /// <param name="defineAccess">The definitions, with any form schema the test adds.</param>
        /// <param name="progIds">Forms the definitions do not register.</param>
        public static IPermissionModelService ModelsRegistering(IDefineAccess defineAccess, params string[] progIds)
        {
            ArgumentNullException.ThrowIfNull(defineAccess);
            return new PermittedModelService(defineAccess, progIds);
        }

        /// <summary>
        /// Admits a form the fixture's definitions do not register, offering Create, Read, Update and Delete, when the
        /// fixture permits all permissions; does nothing otherwise.
        /// </summary>
        /// <param name="fixture">The fixture.</param>
        /// <param name="progId">The ProgId of the form.</param>
        public static void Admit(PolhemTestFixture fixture, string progId)
        {
            ArgumentNullException.ThrowIfNull(fixture);
            if (fixture.GetService<IPermissionModelService>() is PermittedModelService permitted) { permitted.Admit(progId); }
        }

        /// <summary>
        /// Replaces the permission services of a service collection built by <c>AddPolhemFramework</c>.
        /// </summary>
        internal static void Register(IServiceCollection services)
        {
            services.AddSingleton<IPermissionModelService>(sp =>
                new PermittedModelService(sp.GetRequiredService<IDefineAccess>(), []));
            services.AddSingleton<ICompanyAuthorizationService, GrantAll>();
            services.AddSingleton<IScopeResolver, NoScope>();
        }

        private sealed class PermittedModelService : IPermissionModelService
        {
            private readonly IDefineAccess _defineAccess;
            private readonly ConcurrentDictionary<string, byte> _extraProgIds = new(StringComparer.Ordinal);

            public PermittedModelService(IDefineAccess defineAccess, string[] extraProgIds)
            {
                _defineAccess = defineAccess;
                foreach (var progId in extraProgIds) { Admit(progId); }
            }

            public void Admit(string progId) => _extraProgIds.TryAdd(progId, 0);

            public ComposedPermissionModels? Get(string companyId)
            {
                var defineAccess = _defineAccess;
                var extraProgIds = _extraProgIds.Keys;
                var programs = new ProgramSettings();
                foreach (var item in defineAccess.GetProgramSettings().Items ?? [])
                {
                    programs.Items!.Add(new ProgramItem(item.ProgId, item.DisplayName) { Actions = item.Actions });
                }
                foreach (var progId in extraProgIds.Where(id => !programs.Items!.Contains(id)))
                {
                    programs.Items!.Add(new ProgramItem(progId, progId) { Actions = CrudActions });
                }
                return ComposedPermissionModels.Compose(programs, defineAccess.GetPermissionModels(), null, LegacyModelId);
            }

            private string? LegacyModelId(string progId)
            {
                try
                {
                    return _defineAccess.GetFormSchema(progId)?.PermissionModelId;
                }
                catch (FileNotFoundException)
                {
                    // A registered program that has no form, as the production service treats it.
                    return null;
                }
            }
        }

        private sealed class GrantAll : ICompanyAuthorizationService
        {
            public bool Can(Guid accessToken, string modelId, PermissionActions action) => true;

            public bool Can(SessionCompanyScope companyScope, string modelId, PermissionActions action) => true;
        }

        private sealed class NoScope : IScopeResolver
        {
            public FilterNode? ResolveFilter(Guid accessToken, string modelId, PermissionActions action, FormSchema formSchema)
                => null;

            public FilterNode? ResolveFilter(SessionCompanyScope companyScope, string modelId, PermissionActions action, FormSchema formSchema)
                => null;
        }
    }
}
