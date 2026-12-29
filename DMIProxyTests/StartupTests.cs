using DMIProxy.ApplicationService;
using DMIProxy.BusinessEntity;
using DMIProxy.DomainService;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Polly;
using System.Net;

namespace DMIProxyTests;

[TestClass]
public class StartupTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ApplicationStartup_RegistersServicesAndMapsHealthEndpoint()
    {
        using var baseFactory = new WebApplicationFactory<Program>();
        using var factory = baseFactory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.Configure<HealthCheckServiceOptions>(options =>
                {
                    foreach (var registration in options.Registrations
                                 .Where(registration => registration.Name == "privatememory")
                                 .ToArray())
                    {
                        _ = options.Registrations.Remove(registration);
                    }
                })));

        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        _ = Assert.IsInstanceOfType<IClimateDataService>(services.GetRequiredService<IClimateDataService>());
        _ = Assert.IsInstanceOfType<IEdrService>(services.GetRequiredService<IEdrService>());
        _ = Assert.IsInstanceOfType<IMetObsService>(services.GetRequiredService<IMetObsService>());
        _ = Assert.IsInstanceOfType<IWebScrapeService>(services.GetRequiredService<IWebScrapeService>());
        _ = Assert.IsInstanceOfType<ITimeSpanCalculator>(services.GetRequiredService<ITimeSpanCalculator>());
        _ = Assert.IsInstanceOfType<IClimateDataApplicationService>(services.GetRequiredService<IClimateDataApplicationService>());
        _ = Assert.IsInstanceOfType<IEdrApplicationService>(services.GetRequiredService<IEdrApplicationService>());
        _ = Assert.IsInstanceOfType<IMetObsApplicationService>(services.GetRequiredService<IMetObsApplicationService>());
        _ = Assert.IsInstanceOfType<IWeatherForecastService>(services.GetRequiredService<IWeatherForecastService>());
        _ = Assert.IsInstanceOfType<IDateTimeProvider>(services.GetRequiredService<IDateTimeProvider>());
        _ = Assert.IsInstanceOfType<IAsyncPolicy<HttpResponseMessage>>(services.GetRequiredKeyedService<IAsyncPolicy<HttpResponseMessage>>("Edr"));
        _ = Assert.IsInstanceOfType<IAsyncPolicy<HttpResponseMessage>>(services.GetRequiredKeyedService<IAsyncPolicy<HttpResponseMessage>>("Dmi"));
        Assert.AreSame(services.GetRequiredService<EdrStatusHistory>(), services.GetRequiredService<EdrStatusHistory>());

        var httpClientFactory = services.GetRequiredService<IHttpClientFactory>();
        using var edrClient = httpClientFactory.CreateClient("EdrClient");
        using var dmiClient = httpClientFactory.CreateClient("DmiClient");
        using var forecastClient = httpClientFactory.CreateClient("LongTimeOutClient");
        Assert.AreEqual(TimeSpan.FromSeconds(120), edrClient.Timeout);
        Assert.AreEqual(TimeSpan.FromSeconds(120), dmiClient.Timeout);
        Assert.AreEqual(TimeSpan.FromSeconds(120), forecastClient.Timeout);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await client.GetAsync(new Uri("/healthcheck", UriKind.Relative), TestContext.CancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, responseBody);
        Assert.AreEqual("application/json", response.Content.Headers.ContentType?.MediaType);
    }
}
