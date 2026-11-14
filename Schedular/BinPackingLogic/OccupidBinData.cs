using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient; // or Microsoft.Data.SqlClient, matching whichever you used in InsertPos.cs

public static class Occupied
{
    public static void AppendStoredData()
    {
        using (var connection = new SqlConnection(GlobalData.ConnectionString))
        {
            connection.Open();

            string query = @"
                    SELECT 
                    pp.[BinNo], pp.[XPosition], pp.[YPosition], pp.[ZPosition],
                    pp.[partHeight], pp.[partWidth], pp.[partDepth], pp.[ProcessId]
                    FROM [S1958VLS].[dbo].[PartPosition] AS pp";

            using (var cmd = new SqlCommand(query, connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var occupiedBinData = new Dictionary<string, object>
                    {
                        ["BinNo"] = reader["BinNo"],
                        ["XPosition"] = reader["XPosition"],
                        ["YPosition"] = reader["YPosition"],
                        ["ZPosition"] = reader["ZPosition"],
                        ["partHeight"] = reader["partHeight"],
                        ["partWidth"] = reader["partWidth"],
                        ["partDepth"] = reader["partDepth"],
                        ["ProcessId"] = reader["ProcessId"]
                    };

                    GlobalData.OccupiedBinPos.Add(occupiedBinData);
                }
            }
        }
    }
}