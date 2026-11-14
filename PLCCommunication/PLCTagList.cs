using System;
using Microsoft.Data.SqlClient;

namespace VerticalLiftWorker.PLCCommunication
{
	
    public class PlcTag
    {
        public string PlcIpAddress { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
        public int DataBit { get; set; }
        public object? TagData { get; set; }
        public string TagAction { get; set; } = string.Empty;
        public string PlcOperation { get; set; } = string.Empty;
        public string TagType { get; set; } = string.Empty;
    }

    public class PlCTagList
    {
        private readonly string _connectionString;

        public PlCTagList(string connectionString)
        {
            _connectionString = connectionString;
        }

        public PlcTag? GetTag(string plcOperation)
        {
            const string query = @"
                SELECT
                    PLCIPAddress,
                    Tags,
                    DataBit,
                    TagData,
                    TagAction,
                    PLCOperation,
                    TagType
                FROM NewPlcTags
                WHERE PLCOperation = @PLCOperation";

            using var connection = new SqlConnection(_connectionString);
            using var command = new SqlCommand(query, connection);

            command.Parameters.AddWithValue("@PLCOperation", plcOperation);

            connection.Open();

            using var reader = command.ExecuteReader();

            if (! reader.Read())
                return null;

            return new PlcTag
            {
                PlcIpAddress = Convert.ToString(reader["PLCIPAddress"]) ?? string.Empty,
                Tag = Convert.ToString(reader["Tags"]) ?? string.Empty,
                DataBit = Convert.ToInt32(reader["DataBit"]),
                TagData = reader["TagData"] == DBNull.Value ? null : reader["TagData"],
                TagAction = Convert.ToString(reader["TagAction"]) ?? string.Empty,
                PlcOperation = Convert.ToString(reader["PLCOperation"]) ?? string.Empty,
                TagType = Convert.ToString(reader["TagType"]) ?? string.Empty
            };
        }
    }
}
