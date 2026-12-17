using System;
using System.Data;
using Microsoft.Data.SqlClient;
using VerticalLiftWorker.COMMPortEquipment;
using VerticalLiftWorker.Schedular;
using VLS.PLCEquipment;
using ScheduledTask = Model.Tasks.ScheduledTask;
using System.Diagnostics;
using VLS.PLCFaultHandling;
using MyTaskScheduler = VerticalLiftWorker.Schedular.TaskScheduler;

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
                   // && equipmentManager.TaskStatus("TraylockStatus") == 0
                    && equipmentManager.TaskStatus("AutoMode") == 1
                )
                {
                    
                    //Location commmad to PLC to send extractor to the station
                    equipmentManager.WriteExtractorCommand("SIDE",task.Side);
                    equipmentManager.WriteExtractorCommand("TRAY", task.TrayNo);
                    int cycleMode = task.VLSProcessOpr == "Load" ? 1 : 2;
                    equipmentManager.WriteExtractorCommand("CYCLEMODE", cycleMode);
                    //equipmentManager.WriteExtractorCommand("StartLoading", 1);

                   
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
                         var doorNo = task.CellNo;
                        equipmentManager.WriteExtractorCommand("Door" + doorNo, 1);
                        await UpdateDoorStatusAsync(task.TaskProcessId, doorNo, 2);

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
            }
            else if (task.StatusCode == "OnStation" && task.DoorStatus == "0")
            {
                //this logic is if user has not sacnned all bins and physically closed a door the reopen the same door
                
                var nextTask = task.CellNo; // Assuming NextDoorNo is a property of the task object

                if (nextTask !=0)
                {
                    int doorNo = nextTask;
                    //Reopen door 
                    equipmentManager.WriteExtractorCommand("Door" + doorNo, 1);

                    //update in db dorrstatus=1
                    await UpdateDoorStatusAsync(task.TaskProcessId, task.CellNo , 2);
                }
            }
             else if (task.StatusCode == "OnStation" && task.DoorStatus == "1")
            {
                var DoorNo = task.CellNo; // Assuming NextDoorNo is a property of the task object
                if (DoorNo !=0)
                {

                 if (equipmentManager.TaskStatus("ReadDoor"+ DoorNo) == 0)
                {
                    // Update current task DoorStatus = 1
                    await UpdateDoorStatusAsync(task.TaskProcessId, DoorNo, 0);
                }   
                   
                }
            }
            else if (task.StatusCode == "PartScanned" && task.DoorStatus == "1")
            {
                //this logic is once door is opend   Continuously check CloseDoor bit from PLC
                 var DoorNo = task.CellNo;
                // Continuously check CloseDoor bit from PLC
                if (equipmentManager.TaskStatus("ReadDoor"+ DoorNo) == 0)
                {
                    // Update current task DoorStatus = 0
                    await UpdateDoorStatusAsync(task.TaskProcessId, DoorNo, 0);

                    // Get next OnStation task based on BinNo ASC
                    // var NextDoorNo = await db.Tasks
                    // .Where(x => x.StatusCode == "OnStation"
                    //         && x.DoorStatus == null)
                    // .OrderBy(x => x.BinNo)
                    // .FirstOrDefaultAsync();
                    
                 List<ScheduledTask> tasks =
                 MyTaskScheduler.GetPendingTasks(GlobalData.ConnectionString);

            var nextTask = MyTaskScheduler
            .GetPendingTasks(GlobalData.ConnectionString)
            .FirstOrDefault();

            var NextDoorNo = nextTask?.CellNo ?? 0; // Assuming NextDoorNo is a property of the task object

                    if (nextTask != null && NextDoorNo != 0)
                    {
                        // Send next door command to PLC
                        equipmentManager.WriteExtractorCommand("Door" + NextDoorNo, 1);
                         await UpdateDoorStatusAsync(task.TaskProcessId, (int)NextDoorNo , 2);
                    }
                    // else
                    // {
                    //     // No next task found, update to inprocess
                    //     UpdateTaskStatus(task.TaskProcessId, "InProcess");
                    // }
                }
            }
            else if (task.StatusCode == "OnStation" && task.DoorStatus == "2")
            {
                //this logic is  once door is Closed, Continuously check open door  bit from PLC
                 var DoorNo = task.CellNo;
                // Continuously check CloseDoor bit from PLC
                if (equipmentManager.TaskStatus("ReadDoor"+ DoorNo) == 1)
                {
                    // Update current task DoorStatus = 1
                    await UpdateDoorStatusAsync(task.TaskProcessId, DoorNo, 1);
                }                                                                                                                                                                                                                                                                       
                else
                {
                    
                        equipmentManager.WriteExtractorCommand("Door" + DoorNo, 1);
                    
                }
            }
            
        }

        public static async Task<int?> GetDistinctHeightAsync()
        {
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);

            await connection.OpenAsync();

            string query = @"
                SELECT DISTINCT TOP 1 LM.Height
                FROM [S2208VLS].[dbo].[Task] T
                INNER JOIN [S2208VLS].[dbo].[LocationMaster] LM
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

        private static async Task UpdateDoorStatusAsync( int taskProcessId, int CellNo, int doorStatus)
        {
            using var connection =
                new SqlConnection(GlobalData.ConnectionString);

            using var command = new SqlCommand(
                @"UPDATE dbo.[Task]
                SET DoorStatus = @doorStatus
                WHERE TaskProcessId = @TaskProcessId AND CellNo = @CellNo",
                connection);

            command.Parameters.Add(
                "@doorStatus", SqlDbType.Int).Value = doorStatus;

            command.Parameters.Add(
                "@TaskProcessId", SqlDbType.BigInt).Value = taskProcessId;

            command.Parameters.Add(
                "@CellNo", SqlDbType.Int).Value = CellNo;

            connection.Open();

            int rowsAffected = command.ExecuteNonQuery();
        }
    }
}