namespace HeavyEquipmentMonitoring.Services;

public sealed class InvitationAcceptanceResult
{
    public bool Succeeded { get; }
    public string? FailureReason { get; }
    public string? UserID { get; }
    public IReadOnlyList<string> Errors { get; }
    private InvitationAcceptanceResult(bool succeeded, string? failureReason, string? userID, IEnumerable<string>? errors)
    {
        Succeeded = succeeded;
        FailureReason = failureReason;
        UserID = userID;
        Errors = Array.AsReadOnly(
            errors?.ToArray() ?? Array.Empty<string>());
    }

    public static InvitationAcceptanceResult Success( string userID)
    {
        return new InvitationAcceptanceResult(
            true,
            null,
            userID,
            null);
    }

    public static InvitationAcceptanceResult Failure(string failureReason, IEnumerable<string>? errors = null)
    {
        return new InvitationAcceptanceResult(
            false,
            failureReason,
            null,
            errors);
    }
}