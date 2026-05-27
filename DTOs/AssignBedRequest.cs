namespace apdb_8.DTOs
{
    public class AssignBedRequest
    {
        public DateTime From { get; set; }
        public DateTime? To { get; set; }
        public string BedType { get; set; } = null!;
        public string Ward { get; set; } = null!;
    }
}
