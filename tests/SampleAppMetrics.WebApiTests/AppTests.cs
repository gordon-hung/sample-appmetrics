using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace SampleAppMetrics.WebApiTests;

public sealed class AppTests
{
	[Theory]
	[InlineData("ok", HttpStatusCode.OK)]
	[InlineData("notfound", HttpStatusCode.NotFound)]
	[InlineData("badrequest", HttpStatusCode.BadRequest)]
	[InlineData("error", HttpStatusCode.InternalServerError)]
	[InlineData("exception", HttpStatusCode.InternalServerError)]
	public async Task Request_Is_Counted_And_Logged_With_Its_Status_Code(string action, HttpStatusCode expected)
	{
		using var factory = new IsolatedAppFactory();
		using var client = factory.CreateClient();

		using var response = await client.GetAsync($"/api/Test/{action}");
		var metrics = (await client.GetStringAsync("/metrics")).Split('\n');

		Assert.Equal(expected, response.StatusCode);
		var path = $"request_path=\"/api/Test/{action}\"";
		Assert.Single(metrics, x => x.StartsWith("api_request_response_status_receive", StringComparison.Ordinal) && x.Contains(path));
		Assert.Single(metrics, x => x.StartsWith("api_request_response_status_response", StringComparison.Ordinal)
			&& x.Contains(path) && x.Contains($"status_code=\"{(int)expected}\""));

		Assert.Single(factory.LogValues, x => x.ContainsKey("StartTime"));
		var completed = Assert.Single(factory.LogValues, x => x.ContainsKey("ElapsedMilliseconds") && x.ContainsKey("requestPath"));
		Assert.Equal((int)expected, completed["StatusCode"]);
	}

	[Theory]
	[InlineData("/api/info")]
	[InlineData("/live")]
	public async Task Info_And_Health_Requests_Are_Not_Counted(string path)
	{
		using var factory = new IsolatedAppFactory();
		using var client = factory.CreateClient();

		(await client.GetAsync(path)).EnsureSuccessStatusCode();
		var metrics = await client.GetStringAsync("/metrics");

		Assert.Contains("api_request_response_status_start", metrics);
		Assert.DoesNotContain("api_request_response_status_receive", metrics);
	}

	[Theory]
	[InlineData(1, HttpStatusCode.OK)]
	[InlineData(2, HttpStatusCode.BadRequest)]
	[InlineData(3, HttpStatusCode.NotFound)]
	[InlineData(4, HttpStatusCode.InternalServerError)]
	[InlineData(5, HttpStatusCode.InternalServerError)]
	public async Task RandomResponse_Maps_The_Random_Number_To_A_Status(int number, HttpStatusCode expected)
	{
		var random = Substitute.For<Random>();
		random.Next(1, 5).Returns(number);
		using var factory = new IsolatedAppFactory(services => services.AddSingleton(random));
		using var client = factory.CreateClient();

		using var response = await client.GetAsync("/api/Test/randomresponse");

		Assert.Equal(expected, response.StatusCode);
	}

	[Fact]
	public async Task Info_Describes_The_Host()
	{
		using var factory = new IsolatedAppFactory();
		using var client = factory.CreateClient();

		var info = await client.GetFromJsonAsync<JsonElement>("/api/info");

		Assert.Equal(Environment.MachineName, info.GetProperty("machineName").GetString());
		Assert.Equal("Development", info.GetProperty("environment").GetString());
	}

	[Theory]
	[InlineData("/live")]
	[InlineData("/healthz")]
	[InlineData("/openapi/v1.json")]
	public async Task Endpoint_Responds(string path)
	{
		using var factory = new IsolatedAppFactory();
		using var client = factory.CreateClient();

		using var response = await client.GetAsync(path);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
	}
}
