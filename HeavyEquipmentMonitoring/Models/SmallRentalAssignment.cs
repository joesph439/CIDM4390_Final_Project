using System;
using System.ComponentModel.DataAnnotations;

namespace HeavyEquipmentMonitoring.Models
{
    public class SmallRentalAssignment
    {
        [Key]
        public int SmallRentalAssignmentID {get; set;}
        public int SmallRentalID {get; set;}
        public int ProjectID {get; set;}

        [Required]
        [MaxLength(50)]
        public string CrewType {get; set;} = string.Empty;
        public DateTime AssignedDate {get; set;}
        public DateTime? RemovedDate {get; set;}

        [Required]
        public string AssignedByUserID {get; set;} = string.Empty;

        public string? RemovedByUserID {get; set;}
    }
}