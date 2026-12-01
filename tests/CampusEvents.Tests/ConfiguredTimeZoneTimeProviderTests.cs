using CampusEvents.Services;
using Xunit;

namespace CampusEvents.Tests;

public class ConfiguredTimeZoneTimeProviderTests
{
	[Fact]
	public void Create_WithoutZone_UsesSystemClock()
	{
		Assert.Same(TimeProvider.System, ConfiguredTimeZoneTimeProvider.Create(null));
		Assert.Same(TimeProvider.System, ConfiguredTimeZoneTimeProvider.Create("  "));
	}

	[Fact]
	public void Create_WithZone_ReportsLocalTimeInThatZone_RegardlessOfHostZone()
	{
		var provider = ConfiguredTimeZoneTimeProvider.Create("America/Puerto_Rico");
		var local = provider.GetLocalNow();
		Assert.Equal(TimeSpan.FromHours(-4), local.Offset);
		var expected = provider.GetUtcNow().UtcDateTime.AddHours(-4);
		Assert.InRange((local.DateTime - expected).Duration(), TimeSpan.Zero, TimeSpan.FromSeconds(5));
	}

	[Fact]
	public void Create_WithUnknownZone_FailsFast()
	{
		Assert.Throws<TimeZoneNotFoundException>(() => ConfiguredTimeZoneTimeProvider.Create("Not/AZone"));
	}
}
