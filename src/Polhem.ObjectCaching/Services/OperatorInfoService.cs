using Polhem.Definition.Identity;

namespace Polhem.ObjectCaching.Services
{
    /// <summary>
    /// Reads the enabled deployment operator accounts through <see cref="ICacheContainer.OperatorInfo"/>.
    /// </summary>
    public sealed class OperatorInfoService : IOperatorInfoService
    {
        private readonly ICacheContainer _cache;

        /// <summary>
        /// Initializes a new <see cref="OperatorInfoService"/> backed by the supplied cache container.
        /// </summary>
        /// <param name="cache">The cache container hosting the operator cache.</param>
        public OperatorInfoService(ICacheContainer cache)
        {
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        /// <inheritdoc/>
        public OperatorInfo? Get(Guid rowId) => _cache.OperatorInfo.Get(rowId);

        /// <inheritdoc/>
        public void Remove(Guid rowId) => _cache.OperatorInfo.Remove(rowId);
    }
}
