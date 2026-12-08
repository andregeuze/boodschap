namespace Boodschap.Features.Updates;

public sealed class UpdateFeatureOptions
{
	public const string SectionName = "Features:Updates";

	public string Owner { get; set; } = "andregeuze";

	public string Repository { get; set; } = "boodschap";

	public int CacheDurationMinutes { get; set; } = 15;
}