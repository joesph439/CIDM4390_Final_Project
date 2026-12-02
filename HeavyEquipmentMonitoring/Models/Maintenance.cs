using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HeavyEquipmentMonitoring.Models;


public class Maintenance
{
    [Key]
    public int MaintenanceID {get; set;}
    public int EquipmentID {get; set;}
    
    [Required]
    [MaxLength(50)]
    public string MaintenanceType {get; set;} = "Preventive";

    [Required]
    [MaxLength(100)]
    public string ServiceType {get; set;} = string.Empty;

    [MaxLength(1000)]
    public string? Description {get; set;}
    public double? DueEngineHours {get; set;}
    public double? ServiceIntervalHours {get; set;}

    [Required]
    [MaxLength(30)]
    public string Status { get; set; } = "Scheduled";

    [Required]
    [MaxLength(20)]
    public string Priority { get; set; } = "Normal";
    public DateTime CreatedAt {get; set;}
    public DateTime? StartedAt {get; set;}
    public DateTime? ServiceDate {get; set;}
    public DateTime? CancelledAt {get; set;}
    public double? TotalEngineHours {get; set;}
    public string? CompletedByUserID {get; set;}

    [MaxLength(2000)]
    public string? Notes {get; set;}

    [Column(TypeName = "decimal(18,2)")]
    public decimal? ServiceCost {get; set;}
}
