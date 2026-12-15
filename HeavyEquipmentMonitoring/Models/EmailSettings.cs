namespace HeavyEquipmentMonitoring.Models;

public class EmailSettings
{
    public string SmtpHost {get; set;} = string.Empty;
    public int SmtpPort {get; set;} = 587;
    public string SenderName {get; set;} = "Heavy Equipment Monitoring";
    public string SenderEmail {get; set;} = string.Empty;
    public string Username {get; set;} = string.Empty;
    public string Password {get; set;} = string.Empty;
    public bool UseStartTls {get; set;} = true;
}