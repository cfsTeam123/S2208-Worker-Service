using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Diagnostics;

public static class GlobalData 
{
    public static string ConnectionString { get; private set; } = string.Empty;

    public static void Initialize(IConfiguration configuration)
    {
        ConnectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
    }

    public static List<Dictionary<string, object>> BinPartData = new List<Dictionary<string, object>>();
    public static List<Dictionary<string, object>> FinalBindata = new List<Dictionary<string, object>>();
    public static List<Dictionary<string, object>> OccupiedBinPos = new List<Dictionary<string, object>>();
}

public static class ProcessIdSetter
{
    private static int processId = 0;

    public static void SetProcessId(int proId)
    {
        processId = proId;
    }

    public static int GetProcessId()
    {
        return processId;
    }
}