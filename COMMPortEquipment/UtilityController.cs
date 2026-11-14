using System.IO.Ports;

namespace VerticalLiftWorker.COMMPortEquipment;

public static class UtilityController
{
    public static SerialPort CreateSerialPort(
        string portName,
        int baudRate = 9600,
        Parity parity = Parity.None,
        int dataBits = 8,
        StopBits stopBits = StopBits.One,
        Handshake handshake = Handshake.None)
    {
        if (string.IsNullOrWhiteSpace(portName))
            throw new ArgumentException("A COM port name is required.", nameof(portName));
        if (baudRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(baudRate));
        if (dataBits is < 5 or > 8)
            throw new ArgumentOutOfRangeException(nameof(dataBits));

        return new SerialPort(portName, baudRate, parity, dataBits, stopBits)
        {
            Handshake = handshake,
            NewLine = "\r\n",
            ReadTimeout = 250,
            WriteTimeout = 1000
        };
    }
}