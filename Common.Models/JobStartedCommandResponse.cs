namespace Common.Models
{
    /// <summary>
    /// Response returned when a share-all job has been accepted and queued for background processing.
    /// </summary>
    public class JobStartedCommandResponse : CommandResponse
    {
        public Guid? JobId { get; set; }
    }
}
