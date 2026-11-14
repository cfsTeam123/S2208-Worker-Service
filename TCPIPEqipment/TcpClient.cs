using System.Net.Sockets;
using System.Text;

namespace VerticalLiftWorker.TCPIPEqipment;

public sealed class TcpClient : IAsyncDisposable
{
	private readonly string _host;
	private readonly int _port;
	private readonly Encoding _encoding;
	private System.Net.Sockets.TcpClient? _client;
	private StreamReader? _reader;
	private NetworkStream? _stream;

	public TcpClient(string host, int port, Encoding? encoding = null)
	{
		if (string.IsNullOrWhiteSpace(host))
			throw new ArgumentException("A TCP host is required.", nameof(host));
		if (port is < 1 or > 65535)
			throw new ArgumentOutOfRangeException(nameof(port), "The TCP port must be between 1 and 65535.");

		_host = host;
		_port = port;
		_encoding = encoding ?? Encoding.ASCII;
	}

	public async Task ConnectAsync(CancellationToken cancellationToken = default)
	{
		if (_client?.Connected == true)
			return;

		await DisposeConnectionAsync().ConfigureAwait(false);
		var client = new System.Net.Sockets.TcpClient();
		try
		{
			await client.ConnectAsync(_host, _port, cancellationToken).ConfigureAwait(false);
			_client = client;
			_stream = client.GetStream();
			_reader = new StreamReader(_stream, _encoding, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
		}
		catch
		{
			client.Dispose();
			throw;
		}
	}

	public async Task<string?> ReadLineAsync(CancellationToken cancellationToken = default)
	{
		await ConnectAsync(cancellationToken).ConfigureAwait(false);
		return await _reader!.ReadLineAsync(cancellationToken).ConfigureAwait(false);
	}

	public async Task SendAsync(string message, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(message);
		await ConnectAsync(cancellationToken).ConfigureAwait(false);
		var bytes = _encoding.GetBytes(message);
		await _stream!.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
		await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
	}

	public async ValueTask DisposeAsync()
	{
		await DisposeConnectionAsync().ConfigureAwait(false);
		GC.SuppressFinalize(this);
	}

	private async ValueTask DisposeConnectionAsync()
	{
		if (_reader is not null)
			_reader.Dispose();
		else
			_stream?.Dispose();

		_client?.Dispose();
		_reader = null;
		_stream = null;
		_client = null;
	}
}
