using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SampleAppMetrics.WebApi.Controllers;

namespace SampleAppMetrics.WebApiTests;

/// <summary>
/// Hosts the real startup pipeline in memory. Metrics are only exposed through the in-memory <c>/metrics</c> endpoint,
/// so nothing leaves the process. Structured log values are recorded in <see cref="LogValues"/>.
/// </summary>
public sealed class IsolatedAppFactory(Action<IServiceCollection>? configureServices = null) : WebApplicationFactory<InfoController>
{
	private readonly RecordingLoggerProvider _logs = new();

	public IReadOnlyCollection<IReadOnlyDictionary<string, object?>> LogValues => _logs.Values;

	protected override void ConfigureWebHost(IWebHostBuilder builder)
		=> builder
			.UseEnvironment("Development")
			.ConfigureTestServices(services =>
			{
				services.AddLogging(logging => logging.ClearProviders().AddProvider(_logs));
				configureServices?.Invoke(services);
			});

	private sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
	{
		public ConcurrentQueue<IReadOnlyDictionary<string, object?>> Values { get; } = new();

		public ILogger CreateLogger(string categoryName) => this;

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (state is IEnumerable<KeyValuePair<string, object?>> values)
			{
				Values.Enqueue(values.GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.First().Value));
			}
		}

		public void Dispose()
		{
		}
	}
}
