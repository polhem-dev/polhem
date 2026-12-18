namespace Polhem.Definition.Settings
{
    /// <summary>
    /// Gives the permission models a company runs on: the <see cref="PermissionModels"/> definition and the
    /// company's own models, composed over the registered functions by
    /// <see cref="ComposedPermissionModels.Compose"/>.
    /// </summary>
    public interface IPermissionModelService
    {
        /// <summary>
        /// Gets the composed permission models of the company; <c>null</c> when the company id is empty or the
        /// company does not exist.
        /// </summary>
        /// <param name="companyId">The company id.</param>
        ComposedPermissionModels? Get(string companyId);
    }
}
