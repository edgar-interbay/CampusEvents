namespace CampusEvents.Services;

/// <summary>
/// System clock whose "local" wall-clock zone is the configured application zone
/// (Application:TimeZoneId), not the host's zone. The application zone is a deployment
/// decision; when it is unset the host's local zone is used.
/// </summary>
public sealed class ConfiguredTimeZoneTimeProvider : TimeProvider
{
	private readonly TimeZoneInfo _zone;

	public ConfiguredTimeZoneTimeProvider(TimeZoneInfo zone)
	{
		_zone = zone;
	}

	public override TimeZoneInfo LocalTimeZone => _zone;

	public static TimeProvider Create(string? timeZoneId)
	{
		if (string.IsNullOrWhiteSpace(timeZoneId))
		{
			return System;
		}

		// FindSystemTimeZoneById throws for an unknown identifier: fail fast at startup.
		return new ConfiguredTimeZoneTimeProvider(TimeZoneInfo.FindSystemTimeZoneById(timeZoneId));
	}
}
