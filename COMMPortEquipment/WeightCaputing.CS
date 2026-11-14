using System.Globalization;
using System.IO.Ports;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace VerticalLiftWorker.COMMPortEquipment;

public sealed record ComWeightReading(decimal Weight, string RawValue);

public sealed class WeightCaputing
{
	private static readonly Regex WeightPattern = new(
		@"[-+]?(?:\d+(?:[.,]\d+)?|[.,]\d+)",
		RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private readonly string _portName;
	private readonly int _baudRate;
	private readonly Parity _parity;
	private readonly int _dataBits;
	private readonly StopBits _stopBits;
	private readonly Handshake _handshake;

	public WeightCaputing(
		string portName,
		int baudRate = 9600,
		Parity parity = Parity.None,
		int dataBits = 8,
		StopBits stopBits = StopBits.One,
		Handshake handshake = Handshake.None)
	{
		_portName = portName;
		_baudRate = baudRate;
		_parity = parity;
		_dataBits = dataBits;
		_stopBits = stopBits;
		_handshake = handshake;
	}

	public Task<ComWeightReading> CaptureWeightAsync(
		TimeSpan? timeout = null,
		CancellationToken cancellationToken = default)
	{
		return Task.Run(() => CaptureWeight(timeout, cancellationToken), cancellationToken);
	}

	public async IAsyncEnumerable<ComWeightReading> ReadWeightsAsync(
		TimeSpan? timeout = null,
		[EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		using var timeoutSource = CreateTimeoutSource(timeout, cancellationToken);
		using var port = CreatePort();
		port.Open();

		while (!timeoutSource.Token.IsCancellationRequested)
		{
			var rawValue = await ReadLineAsync(port, timeoutSource.Token).ConfigureAwait(false);
			if (rawValue is null)
				yield break;

			yield return ParseWeight(rawValue);
		}
	}

	private ComWeightReading CaptureWeight(TimeSpan? timeout, CancellationToken cancellationToken)
	{
		using var timeoutSource = CreateTimeoutSource(timeout, cancellationToken);
		using var port = CreatePort();
		port.Open();

		var rawValue = ReadLineAsync(port, timeoutSource.Token).GetAwaiter().GetResult();
		if (rawValue is null)
			throw new IOException("The COM scale closed before sending a weight.");

		return ParseWeight(rawValue);
	}

	private SerialPort CreatePort()
	{
		return UtilityController.CreateSerialPort(
			_portName, _baudRate, _parity, _dataBits, _stopBits, _handshake);
	}

	private static Task<string?> ReadLineAsync(SerialPort port, CancellationToken cancellationToken)
	{
		return Task.Run(() =>
		{
			try
			{
				cancellationToken.ThrowIfCancellationRequested();
				return port.ReadLine();
			}
			catch (TimeoutException)
			{
				return null;
			}
		}, cancellationToken);
	}

	private static ComWeightReading ParseWeight(string rawValue)
	{
		var match = WeightPattern.Match(rawValue);
		if (!match.Success)
			throw new FormatException($"The COM response does not contain a numeric weight: '{rawValue}'.");

		var normalizedValue = match.Value.Replace(',', '.');
		if (!decimal.TryParse(normalizedValue, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
				CultureInfo.InvariantCulture, out var weight))
		{
			throw new FormatException($"The COM response contains an invalid weight: '{rawValue}'.");
		}

		return new ComWeightReading(weight, rawValue);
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
