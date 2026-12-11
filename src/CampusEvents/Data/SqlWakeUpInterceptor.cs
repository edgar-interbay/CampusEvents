using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CampusEvents.Data;

/// <summary>
/// Retries opening a SQL connection while a paused serverless Azure SQL database resumes.
/// Only the connection open is retried, before any command runs, so explicit transactions
/// and Event-row locks are never replayed.
/// </summary>
public sealed class SqlWakeUpInterceptor : DbConnectionInterceptor
{
	// 40613: database not currently available (resuming). 40197, 40501, 49918-49920: service busy.
	// 4060: cannot open database during resume. -2 and 53: timeout / network not yet reachable.
	private static readonly HashSet<int> TransientNumbers = [40613, 40197, 40501, 49918, 49919, 49920, 4060, -2, 53];
	private const int MaxAttempts = 6;
	private static readonly TimeSpan Delay = TimeSpan.FromSeconds(10);

	public override async ValueTask<InterceptionResult> ConnectionOpeningAsync(
		DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
		CancellationToken cancellationToken = default)
	{
		if (result.IsSuppressed)
		{
			return result;
		}

		for (var attempt = 1; ; attempt++)
		{
			try
			{
				await connection.OpenAsync(cancellationToken);
				return InterceptionResult.Suppress();
			}
			catch (SqlException exception) when (attempt < MaxAttempts && IsTransient(exception))
			{
				await connection.CloseAsync();
				SqlConnection.ClearPool((SqlConnection)connection);
				await Task.Delay(Delay, cancellationToken);
			}
		}
	}

	public override InterceptionResult ConnectionOpening(
		DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
	{
		if (result.IsSuppressed)
		{
			return result;
		}

		for (var attempt = 1; ; attempt++)
		{
			try
			{
				connection.Open();
				return InterceptionResult.Suppress();
			}
			catch (SqlException exception) when (attempt < MaxAttempts && IsTransient(exception))
			{
				connection.Close();
				SqlConnection.ClearPool((SqlConnection)connection);
				Thread.Sleep(Delay);
			}
		}
	}

	private static bool IsTransient(SqlException exception)
	{
		foreach (SqlError error in exception.Errors)
		{
			if (TransientNumbers.Contains(error.Number))
			{
				return true;
			}
		}

		return false;
	}
}
