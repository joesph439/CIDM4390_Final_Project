using System.ComponentModel.DataAnnotations;

namespace HeavyEquipmentMonitoring.Models;

public class UserInvitation
{
    public int UserInvitationID {get; set;}

    [Required]
    public string UserID {get; set;} = string.Empty;

    [Required]
    [MaxLength(64)]
    public string TokenHash {get; set;} = string.Empty;

    public DateTime CreatedAt {get; set;}

    public DateTime ExpiresAt {get; set;}

    public DateTime? AcceptedAt {get; set;}

    public DateTime? RevokedAt {get; set;}

    [Required]
    public string CreatedByUserID {get; set;} = string.Empty;
}