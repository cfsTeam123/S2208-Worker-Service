using VLS.PLCEquipment;
using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace VLS.PLCFaultHandling
{
    public sealed class FaultCheck
    {
       // private readonly EquipementManager _equipmentManager;
        
        public static void faultHandling(long taskId, string processOpr)
        {
            var equipmentManager = new EquipementManager();
            // Get all fault registers from FaultRemedies
            List<string> registers = GetFaultRegisters();
            foreach (string register in registers)
            {
                // Read PLC fault value
                int faultValue = equipmentManager.ReadFaultRegister(register);
                if (faultValue == 0)
                {
                    ClearResolvedFaults(register, faultValue);
                    continue;
                }

                // Convert decimal to binary
                string binaryValue = DecimalToBinary(faultValue);

                // Check active fault bits
                for (int bit = 0; bit < binaryValue.Length ; bit++)
                {
                    if ((faultValue & (1 << bit)) == 0)
                        continue;

                    // Check whether fault is already recorded
                    if (IsFaultAlreadyExists(register, bit+1))
                        continue;

                    // Get fault details from FaultRemedies
                    var fault = GetFaultDetails(register, bit+1);

                    if (fault == null)
                        continue;

                    // Save fault in current and history tables
                    SaveFaultRecord(
                        register,
                        faultValue,
                        binaryValue,
                        bit+1,
                      fault.Value.Code,
                        processOpr,
                        fault.Value.Remedy
                    );
                }

                // Remove faults whose bits are no longer active
                //ClearResolvedFaults(register, faultValue);
            }
        }

        // Get all PLC fault registers
        private static List<string> GetFaultRegisters()
        {
            var registers = new List<string>();
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);

            using var command = new SqlCommand(
                @"SELECT DISTINCT Register
                FROM dbo.FaultRemedies
                WHERE Register IS NOT NULL
                    AND Register <> ''",
                connection);

            connection.Open();

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                registers.Add(reader["Register"].ToString()!);
            }
            return registers;
        }

        // Decimal to Binary conversion
        private static string DecimalToBinary(int decimalNumber)
        {
            // Check if the number is 0
            if (decimalNumber == 0)
                return "0";
            // Store binary representation
            string binary = "";
            // Convert decimal to binary
            while (decimalNumber > 0)
            {
                int remainder = decimalNumber % 2;
                binary = remainder + binary;
                decimalNumber /= 2;
            }
            return binary;
        }

        // Get fault details from FaultRemedies
        private static (string Code, string Remedy)?
            GetFaultDetails(string register, int bit)
        {
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);

            using var command = new SqlCommand(
                @"SELECT TOP 1 Code, Remedy
                FROM dbo.FaultRemedies
                WHERE Register = @Register
                    AND Bit = @Bit
                ORDER BY Id",
                connection);

            command.Parameters.AddWithValue("@Register", register);
            command.Parameters.AddWithValue("@Bit", bit);
            connection.Open();
            using var reader = command.ExecuteReader();

            if (!reader.Read())
                return null;

            return (
                reader["Code"].ToString()!,
                reader["Remedy"].ToString()!
            );
        }

        // Check duplicate fault
        private static bool IsFaultAlreadyExists(string register, int bit)
        {
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);

            using var command = new SqlCommand(
                @"SELECT COUNT(1)
                FROM dbo.VLSError
                WHERE Register = @Register
                    AND Bit = @Bit",
                connection);

            command.Parameters.AddWithValue("@Register", register);
            command.Parameters.AddWithValue("@Bit", bit);
            connection.Open();
            return Convert.ToInt32(command.ExecuteScalar()) > 0;
        }

        // Save fault in current and history tables
        private static void SaveFaultRecord(
            string register,
            int errorValue,
            string binaryValue,
            int bit,
            string errorType,
            string processOpr,
            string remedy)
        {
            string errorDescription = $"{remedy}";
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            try
            {
                string sql = @"
                    INSERT INTO [S1958VLS].[dbo].[VLSError]
                    (Register, ErrorValue, BinaryValue, Bit,
                    ErrorType, ErrorDesc, Operation, ErrorDate)
                    VALUES
                    (@Register, @ErrorValue, @BinaryValue, @Bit,
                    @ErrorType, @ErrorDesc, @Operation, @ErrorDate);

                    INSERT INTO [S1958VLS].[dbo].[VLSErorrLog]
                    (Register, ErrorValue, BinaryValue, Bit,
                    ErrorType, ErrorDesc, Operation, ErrorDate)
                    VALUES
                    (@Register, @ErrorValue, @BinaryValue, @Bit,
                    @ErrorType, @ErrorDesc, @Operation, @ErrorDate);";
                using var command = new SqlCommand(sql, connection, transaction);
                command.Parameters.AddWithValue("@Register", register);
                command.Parameters.AddWithValue("@ErrorValue", errorValue);
                command.Parameters.AddWithValue("@BinaryValue", binaryValue);
                command.Parameters.AddWithValue("@Bit", bit);
                command.Parameters.AddWithValue("@ErrorType", errorType);
                command.Parameters.AddWithValue("@ErrorDesc", errorDescription);
                command.Parameters.AddWithValue("@Operation", processOpr);
                command.Parameters.AddWithValue("@ErrorDate", DateTime.Now);
                command.ExecuteNonQuery();
                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }


        // Remove resolved faults from current error table
        private static void ClearResolvedFaults(string register, int faultValue)
        {
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);

            using var command = new SqlCommand(
                @"DELETE FROM dbo.VLSError
                WHERE Register = @Register
                    AND ( (@ErrorValue & POWER(CAST(2 AS BIGINT), Bit)) = 0 )",
                connection);

            command.Parameters.AddWithValue("@Register", register);
            command.Parameters.AddWithValue("@ErrorValue", faultValue);

            connection.Open();
            command.ExecuteNonQuery();
        }
       public static void TruncateTempTable()
            {
                using (SqlConnection connection = new SqlConnection(GlobalData.ConnectionString))
                {
                    using (SqlCommand command = new SqlCommand("TRUNCATE TABLE VLSError", connection))
                    {
                        connection.Open();
                        command.ExecuteNonQuery();
                    }
                }
            }
    }
}