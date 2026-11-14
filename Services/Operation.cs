using System;
using System.Data;
using Microsoft.Data.SqlClient;
using VerticalLiftWorker.COMMPortEquipment;
using VerticalLiftWorker.Schedular;
using VLS.PLCEquipment;
using ScheduledTask = Model.Tasks.ScheduledTask;

namespace VerticalLiftWorker.Services
{
    public class Operations
    {
        private static readonly HashSet<long> CapturedTaskWeights = new();
        private static readonly object WeightSync = new();
        public static void StartOperation(ScheduledTask task, int closeDoorStatus = 0)
        {
            if (task == null) throw new ArgumentNullException(nameof(task));

            //var equipementManager = new EquipementManager();

            EquipementManager equipmentManager = new EquipementManager();
            if(task.StatusCode == "Pending")
            {
                //Click on call button on software to start the operation

                if(equipmentManager.TaskStatus("LiftIsBusy") == 1)
                {
                    //Click on call button on software to start the operation
                     //Check system health, lift status, and station status before sending command to PLC
                    if(equipmentManager.TaskStatus("SystemHealthy") == 1
                        && equipmentManager.TaskStatus("ReadyForAuto") == 1
                        && equipmentManager.TaskStatus("HMICONTROL") == 0
                        )
                    {
                       if (equipmentManager.TaskStatus("UnloadStationDn") == 1)
                        {
                            UpdateTaskStatus(task.TaskProcessId, "OnStation");
                        }
                    }
                    else
                    {
                       faultHandling(task.Id, task.VLSProcessOpr);
                    }
                }
                else
                {
                     //Check system health, lift status, and station status before sending command to PLC
                    if(equipmentManager.TaskStatus("SystemHealthy") == 1
                        && equipmentManager.TaskStatus("LiftIsBusy") == 0
                        && equipmentManager.TaskStatus("ReadyForAuto") == 1
                        && equipmentManager.TaskStatus("HMICONTROL") == 0
                        && equipmentManager.TaskStatus("UnloadStationDn") == 0
                        && equipmentManager.TaskStatus("AutoMode") == 1
                    )
                    {
                    //Location commmad to PLC to send extractor to the station
                    equipmentManager.WriteExtractorCommand(
                        "TRAY", task.TrayNo);

                    equipmentManager.WriteExtractorCommand(
                        "SIDE",
                        int.TryParse(task.Side, out var side) ? side : 0);

                    int cycleMode =
                        task.VLSProcessOpr == "Load" ? 1 : 2;

                    equipmentManager.WriteExtractorCommand("CYCLEMODE", cycleMode);
                    //equipmentManager.WriteExtractorCommand("StartLoading", 1);
                    equipmentManager.WriteExtractorCommand("TRAYPICK", 1);
                    equipmentManager.WriteExtractorCommand("FRONTDOOR", 0);
                    equipmentManager.WriteExtractorCommand("BINHEIGHT", 0);
                    equipmentManager.WriteExtractorCommand("STATION", 1);
                    }

                    else if(equipmentManager.TaskStatus("SystemHealthy") == 0
                    && equipmentManager.TaskStatus("Obstacle") == 0)
                    {
                       faultHandling(task.Id, task.VLSProcessOpr);
                    }

                    else if (equipmentManager.TaskStatus("UnloadStationDn") == 1)
                    {
                    UpdateTaskStatus(task.TaskProcessId, "OnStation");
                    }
                  
                }
                //initial give command to PLC to start the operation click on close door button on software to close the door and start the operation
            }else if(task.StatusCode == "InProcess")
            {
                    //Click on close door button on software to close the door and start the operation

                if(equipmentManager.TaskStatus("LiftIsBusy") == 1)
                {
                    //Click on close door button on software to close the door and start the operation
                     //Check system health, lift status, and station status before sending command to PLC
                    if(equipmentManager.TaskStatus("SystemHealthy") == 1
                        && equipmentManager.TaskStatus("ReadyForAuto") == 1
                        && equipmentManager.TaskStatus("HMICONTROL") == 0
                        )
                    {
                       if(equipmentManager.TaskStatus("LoadedToCellDn") == 1)
                        {
                            UpdateTaskStatus(task.TaskProcessId, "Completed");
                        }
                    }
                    else
                    {
                      faultHandling(task.Id, task.VLSProcessOpr);
                    }
                }
                else
                {
                     //Check system health, lift status, and station status before sending command to PLC
                    if(equipmentManager.TaskStatus("SystemHealthy") == 1
                        && equipmentManager.TaskStatus("LiftIsBusy") == 0
                        && equipmentManager.TaskStatus("ReadyForAuto") == 1
                        && equipmentManager.TaskStatus("HMICONTROL") == 0
                        && equipmentManager.TaskStatus("UnloadStationDn") == 0
                        && equipmentManager.TaskStatus("AutoMode") == 1
                    )
                    {
                        //Location commmad to PLC to send extractor to the station
                    equipmentManager.WriteExtractorCommand(
                        "TRAY", task.TrayNo);

                    equipmentManager.WriteExtractorCommand(
                        "SIDE",
                        int.TryParse(task.Side, out var side) ? side : 0);

                    int cycleMode =
                        task.VLSProcessOpr == "Load" ? 1 : 2;

                    equipmentManager.WriteExtractorCommand("CYCLEMODE", cycleMode);
                   // equipmentManager.WriteExtractorCommand("STARTLOADING", 1);
                    equipmentManager.WriteExtractorCommand("TRAYPLACE", 1);
                    equipmentManager.WriteExtractorCommand("FRONTDOOR", 0);
                    equipmentManager.WriteExtractorCommand("BINHEIGHT", 0);
                    equipmentManager.WriteExtractorCommand("STATION", 1);
                    }
                    else if(equipmentManager.TaskStatus("SystemHealthy") == 0
                     && equipmentManager.TaskStatus("Obstacle") == 0)
                    {
                        faultHandling(task.Id, task.VLSProcessOpr);
                    }
                    else if(equipmentManager.TaskStatus("LoadedToCellDn") == 1)
                    {
                        UpdateTaskStatus(task.TaskProcessId, "Completed");
                    }
                }
                //initial give command to PLC to start the operation
            }
        }

        private static void faultHandling(long taskId, string processOpr)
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
                for (int bit = 0; bit < 32; bit++)
                {
                    if ((faultValue & (1 << bit)) == 0)
                        continue;

                    // Check whether fault is already recorded
                    if (IsFaultAlreadyExists(register, bit))
                        continue;

                    // Get fault details from FaultRemedies
                    var fault = GetFaultDetails(register, bit);

                    if (fault == null)
                        continue;

                    // Save fault in current and history tables
                    SaveFaultRecord(
                        register,
                        faultValue,
                        binaryValue,
                        bit,
                      fault.Value.Code,
                        fault.Value.Description,
                        fault.Value.Remedy
                    );
                }

                // Remove faults whose bits are no longer active
                ClearResolvedFaults(register, faultValue);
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
        private static (string Code, string Description, string Remedy)?
            GetFaultDetails(string register, int bit)
        {
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);

            using var command = new SqlCommand(
                @"SELECT TOP 1 Code, Description, Remedy
                FROM dbo.FaultRemedies
                WHERE Register = @Register
                    AND Bit = @Bit
                ORDER BY MTransNo",
                connection);

            command.Parameters.AddWithValue("@Register", register);
            command.Parameters.AddWithValue("@Bit", bit);
            connection.Open();
            using var reader = command.ExecuteReader();

            if (!reader.Read())
                return null;

            return (
                reader["Code"].ToString()!,
                reader["Description"].ToString()!,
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
            string description,
            string remedy)
        {
            string errorDescription = $"{description} | Remedy: {remedy}";
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            try
            {
                string sql = @"
                    INSERT INTO dbo.VLSError
                    (Register, ErrorValue, BinaryValue, Bit,
                    ErrorType, ErrorDesc, Operation, ErrorDate)
                    VALUES
                    (@Register, @ErrorValue, @BinaryValue, @Bit,
                    @ErrorType, @ErrorDesc, @Operation, @ErrorDate);

                    INSERT INTO dbo.VLSErrorLog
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
                command.Parameters.AddWithValue("@Operation", string.Empty);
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
                    AND ( (@FaultValue & POWER(CAST(2 AS BIGINT), Bit)) = 0 )",
                connection);

            command.Parameters.AddWithValue("@Register", register);
            command.Parameters.AddWithValue("@FaultValue", faultValue);

            connection.Open();
            command.ExecuteNonQuery();
        }

       private static void UpdateTaskStatus(
            long TaskProcessId,
            string status)
        {
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);

            using var command = new SqlCommand(
                @"UPDATE dbo.[Task]
                  SET StatusCode = @StatusCode
                  WHERE TaskProcessId = @TaskProcessId",
                connection);

            command.Parameters.Add(
                "@StatusCode", SqlDbType.VarChar, 50).Value = status;

            command.Parameters.Add(
                "@TaskProcessId", SqlDbType.BigInt).Value = TaskProcessId;
            connection.Open();
            int rowsAffected = command.ExecuteNonQuery();
            if (rowsAffected != 1)
            {
                throw new InvalidOperationException(
                $"Task {TaskProcessId}: expected one updated row, " +
                $"but updated {rowsAffected} rows.");
            }
        }

        private static async Task LoadCellWeightUpdateAsync(ScheduledTask task)
        {
            const string portName = "COM1";
            const int baudRate = 9600;
            var weightCapture = new WeightCaputing(portName, baudRate);

            try
            {
                var reading = await weightCapture.CaptureWeightAsync(
                    TimeSpan.FromSeconds(5)).ConfigureAwait(false);

                Console.WriteLine(
                    $"Captured weight {reading.Weight} from tray {task.TrayNo} at station for task {task.Id}.");

                // Persist reading.Weight with the tray/task update when that repository is available.
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                or InvalidOperationException or FormatException or TimeoutException)
            {
                Console.Error.WriteLine(
                    $"Unable to capture weight from {portName} for tray {task.TrayNo}: {exception.Message}");
            }
        }

        private static bool TryMarkWeightAsCaptured(long taskId)
        {
            lock (WeightSync)
            {
                return CapturedTaskWeights.Add(taskId);
            }
        }
    }
}
