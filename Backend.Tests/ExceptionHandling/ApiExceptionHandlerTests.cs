using System.Text.Json;
using Backend.ExceptionHandling;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Backend.Tests.ExceptionHandling;

public sealed class ApiExceptionHandlerTests
{
    [Fact]
    public async Task ReturnsGenericInternalErrorWithoutExceptionDetails()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.TraceIdentifier = "test-trace-id";
        await using var responseBody = new MemoryStream();
        httpContext.Response.Body = responseBody;
        var logger = new CapturingLogger();
        var handler = new ApiExceptionHandler(logger);
        const string internalDetail = "password hash and access token must stay private";

        var handled = await handler.TryHandleAsync(
            httpContext,
            new InvalidOperationException(internalDetail),
            CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, httpContext.Response.StatusCode);

        responseBody.Position = 0;
        using var response = await JsonDocument.ParseAsync(responseBody);
        var responseText = response.RootElement.GetRawText();
        Assert.Equal(
            "An unexpected error occurred.",
            response.RootElement.GetProperty("title").GetString());
        Assert.Equal(
            "test-trace-id",
            response.RootElement.GetProperty("traceId").GetString());
        Assert.DoesNotContain(internalDetail, responseText);
        Assert.DoesNotContain(
            logger.Messages,
            message => message.Contains(internalDetail, StringComparison.Ordinal));
    }

    private sealed class CapturingLogger : ILogger<ApiExceptionHandler>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
            if (exception is not null)
            {
                Messages.Add(exception.ToString());
            }
        }
    }
}
