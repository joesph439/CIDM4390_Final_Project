using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace HeavyEquipmentMonitoring.Models;

public class ApplicationUser : IdentityUser
{
    [MaxLength(100)]
    public string FirstName {get; set;} = string.Empty;

    [MaxLength(100)]
    public string LastName {get; set;} = string.Empty;
    public bool IsDeleted {get; set;} = false;
    public DateTime? DeletedAt {get; set;}
}