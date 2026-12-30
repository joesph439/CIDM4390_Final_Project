namespace HeavyEquipmentMonitoring.Services;

public sealed class InvitationValidationResult
{
    public bool IsValid  {get;}
    public string? FailureReason {get;}
    public int? InvitationID {get;}
    public string? UserID {get;}
    public DateTime? ExpiresAt {get;}

    private InvitationValidationResult( bool isValid, string? failureReason, int? invitationID, string? userID, DateTime? expiresAt)
    {
        IsValid = isValid;
        FailureReason = failureReason;
        InvitationID = invitationID;
        UserID = userID;
        ExpiresAt = expiresAt;
    }

    public static InvitationValidationResult Valid( int invitationID, string userID, DateTime expiresAt)
    {
        return new InvitationValidationResult(
            true,
            null,
            invitationID,
            userID,
            expiresAt);
    }

    public static InvitationValidationResult Invalid( string failureReason)
    {
        return new InvitationValidationResult(
            false,
            failureReason,
            null,
            null,
            null);
    }
}