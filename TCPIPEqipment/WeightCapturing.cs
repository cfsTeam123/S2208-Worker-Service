using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace VerticalLiftWorker.TCPIPEqipment;

public sealed record WeightReading(decimal Weight, string RawValue);

public sealed class WeightCapturing
{
	private static readonly Regex WeightPattern = new(
		@"[-+]?(?:\d+(?:[.,]\d+)?|[.,]\d+)",
		RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private readonly string _host;
	private readonly int _port;

	public WeightCapturing(string host, int port)
	{
		_host = host;
		_port = port;
	}

	public async Task<WeightReading> CaptureWeightAsync(
		TimeSpan? timeout = null,
		CancellationToken cancellationToken = default)
	{
		using var timeoutSource = CreateTimeoutSource(timeout, cancellationToken);
		await using var client = new TcpClient(_host, _port);

		var rawValue = await client.ReadLineAsync(timeoutSource.Token).ConfigureAwait(false);
		if (rawValue is null)
			throw new IOException("The TCP scale closed the connection before sending a weight.");

		return ParseWeight(rawValue);
	}

	public async IAsyncEnumerable<WeightReading> ReadWeightsAsync(
		TimeSpan? timeout = null,
		[EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		using var timeoutSource = CreateTimeoutSource(timeout, cancellationToken);
		await using var client = new TcpClient(_host, _port);

		while (!timeoutSource.Token.IsCancellationRequested)
		{
			var rawValue = await client.ReadLineAsync(timeoutSource.Token).ConfigureAwait(false);
			if (rawValue is null)
				yield break;

			yield return ParseWeight(rawValue);
		}
	}

	private static WeightReading ParseWeight(string rawValue)
	{
		var match = WeightPattern.Match(rawValue);
		if (!match.Success)
			throw new FormatException($"The TCP response does not contain a numeric weight: '{rawValue}'.");

		var normalizedValue = match.Value.Replace(',', '.');
		if (!decimal.TryParse(normalizedValue, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
				CultureInfo.InvariantCulture, out var weight))
		{
			throw new FormatException($"The TCP response contains an invalid weight: '{rawValue}'.");
		}

		return new WeightReading(weight, rawValue);
	}

	private static CancellationTokenSource CreateTimeoutSource(
		TimeSpan? timeout,
		CancellationToken cancellationToken)
	{
		var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		if (timeout is not null)
			timeoutSource.CancelAfter(timeout.Value);

		return timeoutSource;
	}
}
