using System.Security.Cryptography;
using Backend.DependencyInjection;
using Backend.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Backend.Tests.Services;

public sealed class JwtOptionsValidatorTests
{
    private readonly JwtOptionsValidator _validator = new();

    [Fact]
    public void AcceptsBase64KeyWithAtLeast32DecodedBytes()
    {
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        var result = _validator.Validate(
            JwtOptions.SectionName,
            new JwtOptions { SigningKey = key });

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsMissingSigningKey(string? signingKey)
    {
        var result = _validator.Validate(
            JwtOptions.SectionName,
            new JwtOptions { SigningKey = signingKey });

        Assert.False(result.Succeeded);
        Assert.Contains("not configured", result.FailureMessage);
    }

    [Fact]
    public void RejectsInvalidBase64WithoutIncludingConfiguredValueInError()
    {
        var invalidValue = $"not-base64-{Guid.NewGuid():N}";

        var result = _validator.Validate(
            JwtOptions.SectionName,
            new JwtOptions { SigningKey = invalidValue });

        Assert.False(result.Succeeded);
        Assert.Contains("valid Base64", result.FailureMessage);
        Assert.DoesNotContain(invalidValue, result.FailureMessage);
    }

    [Fact]
    public void RejectsBase64KeyShorterThan32DecodedBytes()
    {
        var shortKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(31));

        var result = _validator.Validate(
            JwtOptions.SectionName,
            new JwtOptions { SigningKey = shortKey });

        Assert.False(result.Succeeded);
        Assert.Contains("at least 32 bytes", result.FailureMessage);
    }

    [Fact]
    public async Task InvalidKeyFailsOnHostStartupWithoutLoggingConfiguredValue()
    {
        var signingKey = $"not-base64-{Guid.NewGuid():N}";
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                [$"{JwtOptions.SectionName}:SigningKey"] = signingKey
            });
        var loggerProvider = new CapturingLoggerProvider();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(loggerProvider);
        builder.Services.AddJwtTokenServices();
        using var host = builder.Build();

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => host.StartAsync());

        Assert.Contains("valid Base64", exception.Message);
        Assert.DoesNotContain(signingKey, exception.Message);
        Assert.DoesNotContain(
            loggerProvider.Messages,
            message => message.Contains(signingKey, StringComparison.Ordinal));
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName)
        {
            return new CapturingLogger(Messages);
        }

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(List<string> messages) : ILogger
        {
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
                messages.Add(formatter(state, exception));
                if (exception is not null)
                {
                    messages.Add(exception.ToString());
                }
            }
        }
    }
}
