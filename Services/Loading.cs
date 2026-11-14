using System;
using VerticalLiftWorker.Schedular;
using VLS.PLCEquipment;
using ScheduledTask = Model.Tasks.ScheduledTask;

namespace VerticalLiftWorker.Services
{
    public class Loading
    {
        public static void StartLoading(ScheduledTask task, int closeDoorStatus = 0)
        {
            if (task == null) throw new ArgumentNullException(nameof(task));

            var equipmentManager = new EquipementManager();

            //Check system health, lift status, and station status before sending command to PLC
            if(equipmentManager.TaskStatus("SystemHealth") == 1
            && equipmentManager.TaskStatus("LiftIsBusy") == 0
            && equipmentManager.TaskStatus("StationReached") == 0
            && equipmentManager.TaskStatus("AutoManual") == 1
        
            )
            {
                //Location commmad to PLC to send extractor to the station
                equipmentManager.WriteExtractorCommand("TrayNo", task.TrayNo);
                equipmentManager.WriteExtractorCommand("CellNo", task.CellNo);
                equipmentManager.WriteExtractorCommand("Side", int.TryParse(task.Side, out var side) ? side : 0);
                
                //Send command to PLC to send extractor to the station
                equipmentManager.WriteExtractorCommand("StartLoading", 1);

            }

            else  if(equipmentManager.TaskStatus("SystemHealth") == 1
            && equipmentManager.TaskStatus("LiftIsBusy") == 0
            && equipmentManager.TaskStatus("StationReached") == 1
            && equipmentManager.TaskStatus("AutoManual") == 1
            && closeDoorStatus == 1
            )
            {
                //Location commmad to PLC to send extractor to the station
                equipmentManager.WriteExtractorCommand("TrayNo", task.TrayNo);
                equipmentManager.WriteExtractorCommand("CellNo", task.CellNo);
                equipmentManager.WriteExtractorCommand("Side", int.TryParse(task.Side, out var side) ? side : 0);
                
                //Send command to PLC to send extractor to the station
                equipmentManager.WriteExtractorCommand("StartLoading", 1);

            }
            else if(equipmentManager.TaskStatus("SystemHealth") == 0)
            {
                faultHandling();
            }

            else if(equipmentManager.TaskStatus("CellReached") == 1)
            {
                completeLoading();
            }
        }

        private static void faultHandling()
        {
            
        }

        private static void completeLoading()
        {
           //Update the inventory table with the loaded container, tray, cell, and side information 
           //A store procedure will be called for invetory update
        }
    }
}
