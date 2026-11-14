using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using System.Diagnostics;

public class BinData 
{    
    public List<Dictionary<string, object>> GetBinData(
        string partNo,
        int partHeight,
        int partWidth,
        int partDept,
        double partWeight,
        string binType,
        int qty,
        int binNo)
    {
        // Fetching list of bins belonging to part category
        using (var connection = new SqlConnection(GlobalData.ConnectionString))
        {
            connection.Open();

            // Fetching process Id
            string sqlProcessId = "SELECT isnull(max([ProcessId]),0) + 1 as processID FROM [S1958VLS].[dbo].[PartPosition]";
            int newProcessId;
            using (var pidCmd = new SqlCommand(sqlProcessId, connection))
            {
                newProcessId = Convert.ToInt32(pidCmd.ExecuteScalar());
            }
            ProcessIdSetter.SetProcessId(newProcessId);

            GlobalData.BinPartData.Clear();
            GlobalData.OccupiedBinPos.Clear();
            Occupied.AppendStoredData();

            // Converting mm to cm
            int partWidthCm = partWidth / 10;
            int partHeightCm = partHeight / 10;
            int partDepthCm = partDept / 10;

            // Part object
            var p = new Part(partNo, partWidthCm, partHeightCm, partDepthCm, partWeight, 1);

            // Bin object query
            string sql = @"
                SELECT [BinNo], [width], [height], [depth]
                FROM [S1958VLS].[dbo].[BinMaster]
                WHERE [BinType] = @BinType
                  AND @PartHeight < [height]
                  AND @PartWidth < [width]
                  AND @PartDepth < [depth]
                  AND [DeleteStatus] = 'N'
                  AND [BinNo] != @BinNo";

            Debug.WriteLine($"Executing SQL: {sql} with parameters BinType={binType}, PartHeight={partHeight}, PartWidth={partWidth}, PartDepth={partDept}, BinNo={binNo}");    

            var binObj = new List<Bin>();

            using (var cmd = new SqlCommand(sql, connection))
            {
                cmd.Parameters.AddWithValue("@BinType", binType);
                cmd.Parameters.AddWithValue("@PartHeight", partHeight);
                cmd.Parameters.AddWithValue("@PartWidth", partWidth);
                cmd.Parameters.AddWithValue("@PartDepth", partDept);
                cmd.Parameters.AddWithValue("@BinNo", binNo);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        binObj.Add(new Bin(
                            Convert.ToInt32(reader["BinNo"]),
                            Convert.ToInt32(reader["width"]) / 10,   // width in cm
                            Convert.ToInt32(reader["height"]) / 10,  // height in cm
                            Convert.ToInt32(reader["depth"]) / 10    // depth in cm
                            // MaxWeight and stored-weight lookup are commented out
                        
                        ));
                    }
                }
            }

            // Providing bin for part - one qty at a time will be checked
            for (int i = 0; i < qty; i++)
            {
                foreach (var b in binObj)
                {
                    bool placed = b.PlacePart(p, b.BinNo);
                    if (placed) // placing part in bin
                    {
                        break;
                    }
                }
            }

            InsertPos.InsertPosOfOccupiedPart(partNo);

            // Fetching bins where parts will get loaded in bin
            return GlobalData.BinPartData;
        }
    }
}