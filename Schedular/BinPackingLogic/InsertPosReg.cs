using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.SqlClient; // or Microsoft.Data.SqlClient, depending on your project's package

public static class InsertPos
{
    public static void InsertPosOfOccupiedPart(string partNo)
    {
        int pid = ProcessIdSetter.GetProcessId();

        var partOccupiedParticularBin = GlobalData.OccupiedBinPos
            .Where(part => Convert.ToInt32(part["ProcessId"]) == pid)
            .ToList();

        foreach (var data in partOccupiedParticularBin)
        {
            using (var connection = new SqlConnection(GlobalData.ConnectionString))
            {
                connection.Open();

                string sql = @"
                        INSERT INTO [S1958VLS].[dbo].[PartPosition] (
                        [BinNo],
                        [XPosition],
                        [YPosition],
                        [ZPosition],
                        [partHeight],
                        [partWidth],
                        [partDepth],
                        [PartNo],
                        [ProcessId],
                        [LoadedOn]
                        )
                        VALUES (
                        @BinNo,
                        @XPosition,
                        @YPosition,
                        @ZPosition,
                        @partHeight,
                        @partWidth,
                        @partDepth,
                        @PartNo,
                        @ProcessId,
                        GETDATE()
                    )";

                using (var cmd = new SqlCommand(sql, connection))
                {
                    cmd.Parameters.AddWithValue("@BinNo", data["BinNo"]);
                    cmd.Parameters.AddWithValue("@XPosition", data["XPosition"]);
                    cmd.Parameters.AddWithValue("@YPosition", data["YPosition"]);
                    cmd.Parameters.AddWithValue("@ZPosition", data["ZPosition"]);
                    cmd.Parameters.AddWithValue("@partHeight", data["partHeight"]);
                    cmd.Parameters.AddWithValue("@partWidth", data["partWidth"]);
                    cmd.Parameters.AddWithValue("@partDepth", data["partDepth"]);
                    cmd.Parameters.AddWithValue("@PartNo", partNo);
                    cmd.Parameters.AddWithValue("@ProcessId", pid);

                    cmd.ExecuteNonQuery();
                }
            }
        }

        // connection.Close(); // not needed - the `using` block above disposes/closes the connection automatically
    }
}