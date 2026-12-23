SELECT
    i.UserInvitationID,
    u.Email,

    LENGTH(i.TokenHash) AS TokenHashLength,

    i.CreatedAt,
    i.ExpiresAt,
    i.AcceptedAt,
    i.RevokedAt,

    ROUND(
        (julianday(i.ExpiresAt) -
         julianday(i.CreatedAt)) * 24,
        2
    ) AS ExpirationHours

FROM UserInvitation i

INNER JOIN AspNetUsers u
    ON i.UserID = u.Id

WHERE u.Email = 'invitation-test@example.test'

ORDER BY i.CreatedAt DESC;