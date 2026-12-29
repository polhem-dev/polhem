namespace Polhem.Core.Exceptions
{
    /// <summary>
    /// Thrown when an operation needs a company context but the session has none — it was created
    /// without a company, or signing out has cleared it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The condition is detected at a single choke point rather than per business method: any
    /// repository access whose scope is company-level resolves its database through
    /// <c>IRepositoryDatabaseRouter</c>, and that resolution is impossible without a company.
    /// </para>
    /// <para>
    /// The JSON-RPC transport surfaces this via <c>CompanyNotEntered</c>
    /// (HTTP 409 Conflict semantics); the client reconstructs it from that code so callers can
    /// <c>catch (CompanyNotEnteredException)</c> and return the user to sign-in, where the
    /// company is given: a session never changes company.
    /// This is a recoverable protocol state, not a business message: it must not be shown to the
    /// user verbatim.
    /// </para>
    /// </remarks>
    public sealed class CompanyNotEnteredException : Exception, ILocalizableMessage
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="CompanyNotEnteredException"/> class
        /// with the specified message.
        /// </summary>
        /// <param name="message">The message describing the missing company context.</param>
        public CompanyNotEnteredException(string message) : base(message) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="CompanyNotEnteredException"/> class
        /// with the specified message and a reference to the underlying cause.
        /// </summary>
        /// <param name="message">The message describing the missing company context.</param>
        /// <param name="innerException">The exception that caused this failure.</param>
        public CompanyNotEnteredException(string message, Exception innerException)
            : base(message, innerException) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="CompanyNotEnteredException"/> class with a translatable
        /// message: a language key, its English composite format and the format's arguments.
        /// </summary>
        /// <param name="messageKey">The full language key, <c>"{namespace}.{subKey}"</c>.</param>
        /// <param name="defaultMessage">
        /// The English composite format. Formatted with <paramref name="arguments"/> under the
        /// invariant culture, it becomes <see cref="Exception.Message"/>, which is also the text a
        /// user sees when their culture has no translation.
        /// </param>
        /// <param name="arguments">The values the format places.</param>
        public CompanyNotEnteredException(string messageKey, string defaultMessage, params object?[] arguments)
            : base(LocalizableMessageFormat.Format(defaultMessage, arguments))
        {
            MessageKey = LocalizableMessageFormat.RequireKey(messageKey);
            MessageArguments = arguments ?? [];
        }

        /// <inheritdoc/>
        public string MessageKey { get; } = string.Empty;

        /// <inheritdoc/>
        public IReadOnlyList<object?> MessageArguments { get; } = [];
    }
}
