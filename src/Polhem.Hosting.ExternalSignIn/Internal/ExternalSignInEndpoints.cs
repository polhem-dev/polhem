using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Polhem.OAuth2;
using Polhem.OAuth2.AspNetCore;

namespace Polhem.Hosting.ExternalSignIn.Internal
{
    /// <summary>
    /// The two requests a browser makes during an external sign-in.
    /// </summary>
    internal static partial class ExternalSignInEndpoints
    {
        private const string UnavailableText = "External sign-in is not available right now. Try again later.";

        /// <summary>Sends the browser to the provider.</summary>
        /// <param name="context">The request, with <c>provider</c>, <c>return_url</c> and <c>code_challenge</c>.</param>
        /// <param name="manager">The sign-in manager.</param>
        /// <param name="logger">The logger.</param>
        public static async Task StartAsync(HttpContext context, OAuth2Manager manager, ILogger logger)
        {
            Protect(context.Response);
            var query = context.Request.Query;
            string provider = query["provider"].ToString();
            bool started;
            try
            {
                started = await manager.TryRedirectToAppAuthorizationAsync(context, OperatorClientSource.GetClientName(provider),
                    query["return_url"].ToString(), query["code_challenge"].ToString(), context.RequestAborted).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Boundary: the provider, its settings or the database fail in many ways, and the visitor must not see which.
                LogStartFailed(logger, ex);
                await WriteAsync(context, StatusCodes.Status503ServiceUnavailable, UnavailableText).ConfigureAwait(false);
                return;
            }
            if (!started)
            {
                await WriteAsync(context, StatusCodes.Status400BadRequest,
                    "The sign-in cannot start: the provider or the return address is not accepted.").ConfigureAwait(false);
            }
        }

        /// <summary>Takes the browser back from the provider and sends it to the front end with a one-time code.</summary>
        /// <param name="context">The request.</param>
        /// <param name="manager">The sign-in manager.</param>
        /// <param name="logger">The logger.</param>
        public static async Task CallbackAsync(HttpContext context, OAuth2Manager manager, ILogger logger)
        {
            Protect(context.Response);
            try
            {
                var result = await CompleteAsync(context, manager, logger).ConfigureAwait(false);
                if (await manager.RedirectToAppAsync(context, result, context.RequestAborted).ConfigureAwait(false)) { return; }
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Boundary: the cache that keeps the one-time code may fail in any way, and the visitor must not see how.
                LogCallbackFailed(logger, ex);
                await WriteAsync(context, StatusCodes.Status503ServiceUnavailable, UnavailableText).ConfigureAwait(false);
                return;
            }
            await WriteAsync(context, StatusCodes.Status400BadRequest,
                "This sign-in has expired or was started in another browser. Start again.").ConfigureAwait(false);
        }

        private static async Task<AuthorizationResult> CompleteAsync(HttpContext context, OAuth2Manager manager, ILogger logger)
        {
            try
            {
                var result = await manager.CompleteAuthorizationAsync(context, context.RequestAborted).ConfigureAwait(false);
                if (!result.IsSuccess) { LogRefused(logger, result.Exception); }
                return result;
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Boundary: reading the provider's settings failed. The front end has to hear of it, or a desktop application
                // waits for an answer that never comes.
                LogCallbackFailed(logger, ex);
                return AuthorizationResult.Failure(ex);
            }
        }

        // The addresses carry a code and a state, so no cache keeps them and no next page is told of them.
        private static void Protect(HttpResponse response)
        {
            response.Headers.CacheControl = "no-store";
            response.Headers["Referrer-Policy"] = "no-referrer";
        }

        private static Task WriteAsync(HttpContext context, int statusCode, string text)
        {
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "text/plain; charset=utf-8";
            return context.Response.WriteAsync(text, context.RequestAborted);
        }

        [LoggerMessage(Level = LogLevel.Error, Message = "An external sign-in could not start.")]
        private static partial void LogStartFailed(ILogger logger, Exception exception);

        [LoggerMessage(Level = LogLevel.Error, Message = "An external sign-in could not be completed.")]
        private static partial void LogCallbackFailed(ILogger logger, Exception exception);

        [LoggerMessage(Level = LogLevel.Warning, Message = "An external sign-in was not accepted.")]
        private static partial void LogRefused(ILogger logger, Exception? exception);
    }
}
