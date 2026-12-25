using System;
using System.ComponentModel.DataAnnotations;

namespace HeavyEquipmentMonitoring.Models
{
    public class SmallRental
    {
        [Key]
        public int SmallRentalID {get; set;}

        [Required]
        [MaxLength(50)]
        public string RentalNumber {get; set;} = string.Empty;

        [Required]
        [MaxLength(100)]
        public string EquipmentType {get; set;} = string.Empty;

        [MaxLength(100)]
        public string? EquipmentModel {get; set;}

        [MaxLength(100)]
        public string? SerialNumber {get; set;}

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

        [Required]
        [MaxLength(2000)]
        public string? Notes {get; set;} = string.Empty;

        // RETURN INFORMATION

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