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

                    var DoorNo = await db.Tasks.Where(x => x.StatusCode == "OnStation" && x.DoorStatus == null)
                    .OrderBy(x => x.BinNo) .FirstOrDefaultAsync();
                    equipmentManager.WriteExtractorCommand("Door", DoorNo.CellNo);
                   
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
            }
            else if (task.StatusCode == "OnStation" && task.DoorStatus == "0")
            {
                //this logic is if user has not sacnned all bins and physically closed a door the reopen the same door
                
                var nextTask = await db.Tasks
                    .Where(x => x.StatusCode == "OnStation"
                            && x.DoorStatus == "0")
                    .OrderBy(x => x.BinNo)
                    .FirstOrDefaultAsync();

                if (nextTask != null)
                {
                    int doorNo = nextTask.CellNo;
                    //Reopen door 
                    equipmentManager.WriteExtractorCommand("Door", doorNo);

                    //update in db dorrstatus=1
                    await UpdateDoorStatusAsync(nextTask.TaskProcessId, nextTask.CellNo , 1);
                }
            }
            else if (task.StatusCode == "PartScanned" && task.DoorStatus == "1")
            {
                //this logic is once door is opend   Continuously check CloseDoor bit from PLC
                 var DoorNo = await db.Tasks
                    .Where(x => x.StatusCode == "OnStation"
                            && x.DoorStatus == "1")
                    .OrderBy(x => x.BinNo)
                    .FirstOrDefaultAsync();
                // Continuously check CloseDoor bit from PLC
                if (equipmentManager.TaskStatus("Door"+ DoorNo.CellNo) == 0)
                {
                    // Update current task DoorStatus = 0
                    await UpdateDoorStatusAsync(task.TaskProcessId, DoorNo.CellNo, 0);

                    // Get next OnStation task based on BinNo ASC
                    var NextDoorNo = await db.Tasks
                    .Where(x => x.StatusCode == "OnStation"
                            && x.DoorStatus == null)
                    .OrderBy(x => x.BinNo)
                    .FirstOrDefaultAsync();

                    if (NextDoorNo != null)
                    {
                        // Send next door command to PLC
                        equipmentManager.WriteExtractorCommand("DOOR", NextDoorNo.CellNo);
                         await UpdateDoorStatusAsync(task.TaskProcessId, DoorNo.CellNo, 2);
                    }
                }
            }
            else if (task.StatusCode == "OnStation" && task.DoorStatus =="2")
            {
                //this logic is  once door is Closed, Continuously check open door  bit from PLC
                 var DoorNo = await db.Tasks
                    .Where(x => x.StatusCode == "OnStation"
                            && x.DoorStatus == 2)
                    .OrderBy(x => x.BinNo)
                    .FirstOrDefaultAsync();
                // Continuously check CloseDoor bit from PLC
                if (equipmentManager.TaskStatus("Door"+ DoorNo.CellNo) == 1)
                {
                    // Update current task DoorStatus = 1
                    await UpdateDoorStatusAsync(task.TaskProcessId, DoorNo.CellNo, 1);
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
            using (var db = new S2208VLSContext())
            {
                var task = await db.Tasks
                    .FirstOrDefaultAsync(x => x.TaskProcessId == taskProcessId && x.CellNo == CellNo);

                if (task != null)
                {
                    task.DoorStatus = doorStatus;
                    await db.SaveChangesAsync();
                }
            }
        }
    }
}