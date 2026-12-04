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
            var task = GetPendingTasks().FirstOrDefault();

            if (task == null)
            {
                Console.WriteLine("No pending task found.");
                return;
            }

            Console.WriteLine($"Task found: {task.Id}");
            Console.WriteLine($"Task Status: {task.StatusCode}");

            await Operations.StartOperation(task, 0);
        }

        public List<ScheduledTask> GetPendingTasks()
        {
            var tasks = new List<ScheduledTask>();
            using var connection = new SqlConnection(_connectionString);
            using var command = new SqlCommand(
                @"SELECT TOP 1 *
                FROM dbo.[Task]
                WHERE StatusCode IN ('Pending', 'Inprocess')
                ORDER BY Id",
                connection);
            connection.Open();

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                tasks.Add(new ScheduledTask
                {
                    Id = Convert.ToInt64(reader["Id"]),
                    TaskProcessId = Convert.ToInt32(reader["TaskProcessId"]),
                    ToolSetId = Convert.ToInt32(reader["ToolSetId"]),
                    VerticalLiftNo = Convert.ToInt32(reader["VerticalLiftNo"]),
                    ContainerNo = Convert.ToInt32(reader["ContainerNo"]),
                    TrayNo = Convert.ToInt32(reader["TrayNo"]),
                    CellNo = Convert.ToInt32(reader["CellNo"]),
                    DoorNo = Convert.ToInt32(reader["DoorNo"]),
                    Side = Convert.ToInt32(reader["Side"]),
                    WorkerServiceStatus = reader["WorkerServiceStatus"] as string ?? "",
                    StatusCode = reader["StatusCode"] as string ?? "",

                    ErrorCode = reader["ErrorCode"] == DBNull.Value
                        ? 0
                        : Convert.ToInt32(reader["ErrorCode"]),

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
