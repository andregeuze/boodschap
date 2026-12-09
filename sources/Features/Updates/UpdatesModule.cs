using System.Net.Http.Headers;
using Boodschap.Features.Updates.Application.Contracts;
using Boodschap.Features.Updates.Infrastructure;

namespace Boodschap.Features.Updates;

public static class UpdatesModule
{
	public const string HttpClientName = "GitHubUpdates";
	public const string ApkHttpClientName = "AndroidApkDownload";

	public static IServiceCollection AddAndroidUpdatesFeature(this IServiceCollection services, IConfiguration configuration)
	{
		services.Configure<UpdateFeatureOptions>(configuration.GetSection(UpdateFeatureOptions.SectionName));
		services.AddHttpClient(HttpClientName, client =>
		{
			client.BaseAddress = new Uri("https://api.github.com/");
			client.Timeout = TimeSpan.FromSeconds(10);
			client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Boodschap", "1.0"));
			client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
		});
		services.AddHttpClient(ApkHttpClientName, client =>
		{
			client.Timeout = TimeSpan.FromMinutes(10);
			client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Boodschap", "1.0"));
		});
		services.AddSingleton<IAndroidUpdateCheckService, GitHubAndroidUpdateCheckService>();
		services.AddSingleton<IAndroidApkDownloader, AndroidApkDownloader>();
		return services;
	}
}