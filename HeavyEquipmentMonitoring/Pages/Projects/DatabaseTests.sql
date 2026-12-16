SELECT
    Id,
    FirstName,
    LastName,
    Email,
    EmailConfirmed,
    IsDeleted,

    CASE
        WHEN PasswordHash IS NULL
          OR TRIM(PasswordHash) = ''
        THEN 'Not Configured'
        ELSE 'Configured'
    END AS PasswordState,

    CASE
        WHEN SecurityStamp IS NULL
          OR TRIM(SecurityStamp) = ''
        THEN 'Missing'
        ELSE 'Configured'
    END AS SecurityStampState

FROM AspNetUsers
ORDER BY FirstName, LastName;