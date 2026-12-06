using System;
using System.ComponentModel.DataAnnotations;

namespace HeavyEquipmentMonitoring.Models
{
    public class RentalEquipment
    {
        [Key]
        public int RentalEquipmentID {get; set;}
        public int EquipmentID {get; set;}

        [Required]
        [MaxLength(150)]
        public string RentalCompany {get; set;} = string.Empty;

        [MaxLength(100)]
        public string? RentalAgreementNumber {get; set;}
        public DateTime StartDate {get; set;}
        public DateTime? EndDate {get; set;}
        public decimal? RentalRate {get; set;}

        [MaxLength(20)]
        public string? RateType {get; set;}
        public double StartingEngineHours {get; set;}
        public double? ReturningEngineHours {get; set;}

        [MaxLength(2000)]
        public string? Notes {get; set;}

        [MaxLength(100)]
        public string? ReturnCondition {get; set;}

        [MaxLength(2000)]
        public string? ReturnNotes {get; set;}

        // RECORD TRACKING

        public DateTime CreatedAt {get; set;}
        public DateTime? UpdatedAt {get; set;}

        [Required]
        public string CreatedByUserID {get; set;} = string.Empty;
        public string? ReturnedByUserID {get; set;}
    }
}