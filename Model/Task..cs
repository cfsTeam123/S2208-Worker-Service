namespace Model.Tasks
{
    public  class ScheduledTask
    {
        public long Id { get; set; }
        public int TaskProcessId { get; set; }
        // public int ToolSetId { get; set; }
        public int VerticalLiftNo { get; set; }
        public int DoorNo { get; set; }
        public int ContainerNo { get; set; }
        public int TrayNo { get; set; }
        public int CellNo { get; set; }
        public int Side { get; set; }
        public string? WorkerServiceStatus { get; set; }
        public string? StatusCode { get; set; }
        public string? DoorStatus { get; set; }
        public int ErrorCode { get; set; }
        public string? BinBarcode { get; set; }
        public string? VerifyBinBarcode { get; set; }
        public DateTime OpDateTime { get; set; }
        public DateTime ProcessStartDateTime { get; set; }
        public DateTime ProcessEndDateTime { get; set; }
        public string? VLSProcessOpr { get; set; }
    }
}