using System.ComponentModel.DataAnnotations;

namespace HeavyEquipmentMonitoring.Models;

public class DailyInspection
{
    [Key]
    public int DailyID {get; set;}
    public int InspectionID {get; set;}
    public int EquipmentID {get; set;}

    [Required]
    public string UserID {get; set;} = string.Empty;

    [Required]
    [MaxLength(500)]
    public string CheckListItem {get; set;} = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Status {get; set;}  = "Pending";

    [Required]
    [MaxLength(20)]
    public string Severity {get; set;} = "None";

    [MaxLength(1000)]
    public string? Notes {get; set;}
}
