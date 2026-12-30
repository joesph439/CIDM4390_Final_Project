using System.ComponentModel.DataAnnotations;

namespace HeavyEquipmentMonitoring.Models;

public class Alert
{
    public int AlertID  {get; set;}

    public int EquipmentID {get; set;}

    public int? InspectionID {get; set;}

    public int? DailyID {get; set;}

    [Required]
    [MaxLength(50)]
    public string AlertCode {get; set;} = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Severity {get; set;} = "Unclassified";

    [Required]
    [MaxLength(2000)]
    public string Message {get; set;} = string.Empty;
    public DateTime CreatedAt {get; set;}

    // ALERT RESOLUTION INFORMATION

    public DateTime? ResolvedAt {get; set;}
    public string? ResolvedByUserID {get; set;}

    [MaxLength(2000)]
    public string? ResolutionNotes {get; set;}
}