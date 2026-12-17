using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.Data.SqlClient;
using VerticalLiftWorker.Services;
using ScheduledTask = Model.Tasks.ScheduledTask;

namespace VerticalLiftWorker.Schedular
{
    public sealed class TaskScheduler
    {
        public readonly string _connectionString;
        private readonly Loading _loading;
        ///private readonly Unloading _unloading;

        public TaskScheduler(string connectionString, Loading loading)
        {
            _connectionString = connectionString;
            _loading = loading;
            ///_unloading = unloading;
        }
      
        public async Task ProcessTask()
        {
            var task = GetPendingTasks(_connectionString).FirstOrDefault();

            if (task == null)
            {
                Console.WriteLine("No pending task found.");
                return;
            }

            Console.WriteLine($"Task found: {task.Id}");
            Console.WriteLine($"Task Status: {task.StatusCode}");

            await Operations.StartOperation(task, 0);
        }

        public static List<ScheduledTask> GetPendingTasks(string connectionString)
        {
            var tasks = new List<ScheduledTask>();
            using var connection = new SqlConnection(connectionString);
            using var command = new SqlCommand(
                @"SELECT TOP 1 *
                    FROM dbo.[Task]
                    WHERE StatusCode IN ('Pending', 'Inprocess', 'OnStation', 'PartScanned')
                    AND NOT (
                        StatusCode = 'PartScanned'
                        AND DoorStatus = 0
                    )
                    ORDER BY
                        CASE
                            WHEN StatusCode = 'PartScanned' AND DoorStatus = 1 THEN 1
                            WHEN StatusCode = 'OnStation' THEN 2
                            WHEN StatusCode = 'PartScanned' AND DoorStatus IS NULL THEN 3
                            WHEN StatusCode = 'Pending' THEN 4
                            WHEN StatusCode = 'Inprocess' THEN 5
                            ELSE 6
                        END,
                        CASE
                            WHEN StatusCode = 'Pending' THEN CellNo
                            WHEN StatusCode = 'OnStation' THEN CellNo
                            WHEN StatusCode = 'PartScanned' THEN -CellNo
                        END ASC;",
                connection);
            connection.Open();

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                tasks.Add(new ScheduledTask
                {
                    Id = reader["Id"] == DBNull.Value ? 0 : Convert.ToInt64(reader["Id"]),

                    TaskProcessId = reader["TaskProcessId"] == DBNull.Value ? 0 : Convert.ToInt32(reader["TaskProcessId"]),

                    // ToolSetId = reader["ToolSetId"] == DBNull.Value ? 0 : Convert.ToInt32(reader["ToolSetId"]),

                    VerticalLiftNo = reader["VerticalLiftNo"] == DBNull.Value ? 0 : Convert.ToInt32(reader["VerticalLiftNo"]),

                    ContainerNo = reader["ContainerNo"] == DBNull.Value ? 0 : Convert.ToInt32(reader["ContainerNo"]),

                    TrayNo = reader["TrayNo"] == DBNull.Value ? 0 : Convert.ToInt32(reader["TrayNo"]),


                    CellNo = reader["CellNo"] == DBNull.Value ? 0 : Convert.ToInt32(reader["CellNo"]),

                    Side = reader["Side"] == DBNull.Value ? 0 : Convert.ToInt32(reader["Side"]),

                    WorkerServiceStatus = reader["WorkerServiceStatus"] as string ?? "",

                    DoorStatus = reader["DoorStatus"] as string ?? "",


                    StatusCode = reader["StatusCode"] as string ?? "",

                    BinBarcode = reader["BinBarcode"] as string ?? "",

                    VerifyBinBarcode = reader["VerifyBinBarcode"] as string ?? "",

                    OpDateTime = reader["OpDateTime"] == DBNull.Value
                        ? default
                        : Convert.ToDateTime(reader["OpDateTime"]),

                    ProcessStartDateTime = reader["ProcessStartDateTime"] == DBNull.Value
                        ? default
                        : Convert.ToDateTime(reader["ProcessStartDateTime"]),

                    ProcessEndDateTime = reader["ProcessEndDateTime"] == DBNull.Value
                        ? default
                        : Convert.ToDateTime(reader["ProcessEndDateTime"]),

                    VLSProcessOpr = reader["VLSProcessOpr"] as string ?? ""
                });
            }

            return tasks;
        }

        // private void MarkAsAssigned(long TaskProcessId)
        // {
        //     using var connection = new SqlConnection(GlobalData.ConnectionString);
        //     using var command = new SqlCommand(
        //         "UPDATE dbo.[Task] SET WorkerServiceStatus = 'Assigned', ProcessStartDateTime = GETDATE() WHERE TaskProcessId = @TaskProcessId",
        //         connection);

        //     command.Parameters.Add("@TaskProcessId", SqlDbType.BigInt).Value = TaskProcessId;

        //     connection.Open();
        //     command.ExecuteNonQuery();
        // }
    }
}
