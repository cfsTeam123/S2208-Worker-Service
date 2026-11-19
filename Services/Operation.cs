using System;
using System.Data;
using Microsoft.Data.SqlClient;
using VerticalLiftWorker.COMMPortEquipment;
using VerticalLiftWorker.Schedular;
using VLS.PLCEquipment;
using ScheduledTask = Model.Tasks.ScheduledTask;
using System.Diagnostics;
using VLS.PLCFaultHandling;

namespace VerticalLiftWorker.Services
{
    public class Operations
    {
        private static readonly HashSet<long> CapturedTaskWeights = new();
        private static readonly object WeightSync = new();
       public static async Task StartOperation(ScheduledTask task, int closeDoorStatus = 0)
        {
            if (task == null) throw new ArgumentNullException(nameof(task));

            //var equipementManager = new EquipementManager();

            EquipementManager equipmentManager = new EquipementManager();
            if(task.StatusCode == "Pending" || task.StatusCode == "InProcess")
            {
                //Click on call button on software to start the operation

                if(equipmentManager.TaskStatus("SystemHealthy") == 1
                    && equipmentManager.TaskStatus("LiftIsBusy") == 0
                    && equipmentManager.TaskStatus("ReadyForAuto") == 1
                    && equipmentManager.TaskStatus("HMICONTROL") == 0
                    && equipmentManager.TaskStatus("UnloadStationDn") == 0
                    && equipmentManager.TaskStatus("LoadedToCellDn") == 0
                    && equipmentManager.TaskStatus("TraylockStatus") == 0
                    && equipmentManager.TaskStatus("AutoMode") == 1
                )
                {
                    
                     //Location commmad to PLC to send extractor to the station
                    equipmentManager.WriteExtractorCommand("SIDE",task.Side);
                    equipmentManager.WriteExtractorCommand("TRAY", task.TrayNo);
                    int cycleMode = task.VLSProcessOpr == "Load" ? 1 : 2;
                    equipmentManager.WriteExtractorCommand("CYCLEMODE", cycleMode);
                    //equipmentManager.WriteExtractorCommand("StartLoading", 1);
                    //equipmentManager.WriteExtractorCommand("FRONTDOOR", 0);
                   
                  if (task.StatusCode == "InProcess")
                    {
                        int? height = await GetDistinctHeightAsync();

                        if (height.HasValue)
                        {
                            equipmentManager.WriteExtractorCommand("BINHEIGHT", height.Value);
                        }

                        equipmentManager.WriteExtractorCommand("TRAYPLACE", true);
                    }
                    else if (task.StatusCode == "Pending")
                    {
                        equipmentManager.WriteExtractorCommand("BINHEIGHT", 0);
                        equipmentManager.WriteExtractorCommand("TRAYPICK", true);
                    }
                        
                    equipmentManager.WriteExtractorCommand("STATION", 1);
                    
                }

                else if (equipmentManager.TaskStatus("UnloadStationDn") == 1 && task.StatusCode == "Pending")
                {
                        UpdateTaskStatus(task.TaskProcessId, "OnStation");
                        //equipmentManager.WriteExtractorCommand("UnloadStationDn", false);
                        equipmentManager.WriteExtractorCommand("DoneResetBit", 1);

                }
                       
                        
                else if(equipmentManager.TaskStatus("LoadedToCellDn") == 1 && task.StatusCode == "InProcess")
                {
                        UpdateTaskStatus(task.TaskProcessId, "Completed");
                        //equipmentManager.WriteExtractorCommand("LoadedToCellDn", false);
                        equipmentManager.WriteExtractorCommand("DoneResetBit", 1);
                }
               
                else if(equipmentManager.TaskStatus("SystemHealthy") == 0) {
                             Debug.WriteLine("error: System is not healthy, cannot start operation.");
                       FaultCheck.faultHandling(task.Id, task.VLSProcessOpr ?? "");
                }
                  else if( equipmentManager.TaskStatus("Obstacle") == 1) {
                             Debug.WriteLine("Obstacle detected, waiting for obstacle to clear before starting operation.");
                        // FaultCheck.faultHandling(task.Id, task.VLSProcessOpr);
                }

                if(equipmentManager.TaskStatus("SystemHealthy") == 1)
                {
                    FaultCheck.TruncateTempTable();
                }

                //initial give command to PLC to start the operation click on close door button on software to close the door and start the operation
            }
            
        }

      public static async Task<int?> GetDistinctHeightAsync()
        {
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);

            await connection.OpenAsync();

            string query = @"
                SELECT DISTINCT TOP 1 LM.Height
                FROM [S1958VLS].[dbo].[Task] T
                INNER JOIN [S1958VLS].[dbo].[LocationMaster] LM
                    ON T.Side = LM.Side
                    AND T.TrayNo = LM.TrayNo
                WHERE T.TaskProcessId IS NOT NULL
                AND LM.Height IS NOT NULL
                ORDER BY LM.Height";

            using SqlCommand cmd = new SqlCommand(query, connection);

            var result = await cmd.ExecuteScalarAsync();

            return result == null || result == DBNull.Value
                ? null
                : Convert.ToInt32(result);
        }

      private static void UpdateTaskStatus(long TaskProcessId, string status)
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

            if (rowsAffected == 0)
            {
                Debug.WriteLine(
                    $"No task found for TaskProcessId: {TaskProcessId}");
            }
            else
            {
                Debug.WriteLine(
                    $"{rowsAffected} rows updated for TaskProcessId: {TaskProcessId}");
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