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
    public double? PreviousEngineHours {get; set;}
    public double? EngineHourAdjustment {get; set;}

    [MaxLength(10)]
    public string? SignatureInitials {get; set;}

    [MaxLength(256)]
    public string? SignedByName {get; set;}
    public DateTime? SignedAt {get; set;}
    public bool SignatureConfirmed {get; set;}

    // SUPERVISOR REVIEW
    public string? ReviewedByUserID {get; set;}

    [MaxLength(256)]
    public string? ReviewedByName {get; set;}
    public DateTime? ReviewedAt {get; set;}
    
    [MaxLength(30)]
    public string ReviewStatus {get; set;} = "Not Required";

    [MaxLength(2000)]
    public string? ReviewNotes {get; set;}
}
