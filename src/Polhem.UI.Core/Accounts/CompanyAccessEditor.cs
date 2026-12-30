using Polhem.Api.Contracts.Form;

namespace Polhem.UI.Core.Accounts
{
    /// <summary>
    /// The companies an account of the head company may enter while the user edits them, the same in every front end.
    /// </summary>
    /// <remarks>The server checks every change again, and takes only the companies that changed.</remarks>
    internal sealed class CompanyAccessEditor(IGroupAccessConnector connector, Guid rowId)
    {
        /// <summary>Gets the companies, once <see cref="LoadAsync"/> has read them.</summary>
        public IReadOnlyList<CompanyAccessRow> Rows { get; private set; } = [];

        /// <summary>Gets the companies whose grant saving deletes.</summary>
        public IReadOnlyList<CompanyAccessRow> GetRemoved() => [.. Rows.Where(row => row is { CanChange: true, IsChecked: false, Access.Granted: true })];

        private IEnumerable<CompanyAccessRow> Added => Rows.Where(row => row is { CanChange: true, IsChecked: true, Access.Granted: false });

        /// <summary>Gets the names of the companies whose grant saving deletes, for the question asked first.</summary>
        /// <param name="separator">The text between two names.</param>
        public string DescribeRemoved(string separator)
            => string.Join(separator, GetRemoved().Select(row => $"{row.Access.CompanyId} {row.Access.CompanyName}".Trim()));

        /// <summary>Reads the companies.</summary>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public async Task LoadAsync(CancellationToken cancellationToken = default)
        {
            var response = await connector.GetCompanyAccessAsync(rowId, cancellationToken).ConfigureAwait(true);
            Rows = [.. (response.Companies ?? []).Select(access => new CompanyAccessRow(access))];
        }

        /// <summary>Sends what changed; nothing when nothing did.</summary>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public async Task SaveAsync(CancellationToken cancellationToken = default)
        {
            string[] added = [.. Added.Select(row => row.Access.CompanyId)];
            string[] removed = [.. GetRemoved().Select(row => row.Access.CompanyId)];
            if (added.Length == 0 && removed.Length == 0) { return; }
            await connector.SetCompanyAccessAsync(rowId, added, removed, cancellationToken).ConfigureAwait(true);
        }
    }
}
