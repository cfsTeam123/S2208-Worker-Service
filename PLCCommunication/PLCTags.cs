using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using S7.Net;

namespace VLS.PLCTags
{
    public static class PLCTags
    {
        private static readonly object SyncRoot = new();
        private static Plc? plc;
        private static string plcIp = "192.168.20.249";
        private static short rack;
        private static short slot = 1;
        private static CpuType cpuType = CpuType.S71500;
        private static Dictionary<string, string> tagList = new(StringComparer.OrdinalIgnoreCase);

        public static void Configure(IConfiguration configuration)
        {
            plcIp = configuration["PLC:IpAddress"] ?? plcIp;
            rack = configuration.GetValue<short?>("PLC:Rack") ?? rack;
            slot = configuration.GetValue<short?>("PLC:Slot") ?? slot;

            if (Enum.TryParse(configuration["PLC:CpuType"], true, out CpuType configuredCpuType))
                cpuType = configuredCpuType;

            tagList = configuration.GetSection("PLC:Tags")
                .Get<Dictionary<string, string>>() ?? new(StringComparer.OrdinalIgnoreCase);
        }

        public static Task Connect()
        {
            lock (SyncRoot)
            {
                if (plc?.IsConnected == true)
                    return Task.CompletedTask;

                plc?.Close();
                plc = new Plc(cpuType, plcIp, rack, slot);
                plc.Open();
                Debug.WriteLine($"Connected to Siemens S7 PLC at {plcIp} (rack {rack}, slot {slot}).");
            }

            return Task.CompletedTask;
        }

        private static Plc GetPlc()
        {
            if (plc?.IsConnected != true)
                Connect().GetAwaiter().GetResult();

            return plc ?? throw new InvalidOperationException("S7 PLC is not configured.");
        }

        public static void Disconnect()
        {
            lock (SyncRoot)
            {
                plc?.Close();
                plc = null;
            }
        }

        public static object ReadTag(string tagName, string PLCOpertion )
        {
            var address = GetAddress(tagName);
            var value = GetPlc().Read(address)
                ?? throw new InvalidOperationException($"S7 returned null for tag '{tagName}'.");
            Debug.WriteLine($"Read tag '{tagName}' {PLCOpertion} at '{address}': {value}");
            return value;
        }

        public static int ReadTagInt(string tagName, string PLCOpertion) => Convert.ToInt32(ReadTag(tagName, PLCOpertion));

        public static Dictionary<string, object> ReadMultipleTags(string PLCOpertion, params string[] tagNames)
        {
            var results = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var tagName in tagNames)
            {
                if (tagList.ContainsKey(tagName))
                    results[tagName] = ReadTag(tagName, PLCOpertion);
            }

            return results;
        }

        public static void WriteTag(string tagName, object value, string operation)
        {
            ArgumentNullException.ThrowIfNull(value);
            var address = GetAddress(tagName);
            GetPlc().Write(address, value);
            Debug.WriteLine($"Wrote tag '{tagName}', {operation}, at '{address}': {value}");
            
        }

        private static string GetAddress(string tagName)
        {
            if (tagList.TryGetValue(tagName, out var address) && !string.IsNullOrWhiteSpace(address))
                return address;

            if (!string.IsNullOrWhiteSpace(tagName))
                return tagName;

            throw new ArgumentException($"No S7 address configured for tag '{tagName}'. Add PLC:Tags:{tagName} to appsettings.json.");
        }
    }
}
