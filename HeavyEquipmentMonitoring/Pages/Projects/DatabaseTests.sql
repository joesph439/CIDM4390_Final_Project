SELECT
    d.DailyID,
    d.UserID

FROM DailyInspection d

LEFT JOIN AspNetUsers u
    ON d.UserID = u.Id

WHERE u.Id IS NULL;