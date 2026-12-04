using System.ComponentModel.DataAnnotations;

namespace HeavyEquipmentMonitoring.Models;

public class Inspection
{
    [Key]
    public int InspectionID {get; set;}
    public int EquipmentID {get; set;}

    [Required]
    public string UserID {get; set;} = string.Empty;
    public int? ProjEquipID {get; set;}
    public DateTime InspectionDate {get; set;}
    public DateTime StartedAt {get; set;}
    public DateTime? CompletedAt {get; set;}

    [Required]
    [MaxLength(30)]
    public string Status {get; set;}  = "Draft";
    public double? EngineHoursAtInspection {get; set;}
    public bool HasCriticalDefect {get; set;} = false;

    [MaxLength(2000)]
    public string? Notes {get; set;}
}
