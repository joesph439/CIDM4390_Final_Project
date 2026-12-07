SELECT
    r.RentalEquipmentID,
    e.EquipmentNumber,
    e.OwnershipType,
    e.IsReturnedRental,
    e.EngineStatus,
    r.RentalCompany,
    r.StartDate,
    r.EndDate,
    ROUND(r.StartingEngineHours, 2)
        AS StartingHours,
    ROUND(r.ReturningEngineHours, 2)
        AS ReturningHours,
    ROUND(
        r.ReturningEngineHours -
        r.StartingEngineHours, 2
    ) AS RentalHoursUsed,
    r.ReturnCondition,
    r.ReturnNotes,
    u.UserName AS ReturnedBy

FROM RentalEquipment r

INNER JOIN Equipment e
    ON r.EquipmentID = e.EquipmentID

LEFT JOIN AspNetUsers u
    ON r.ReturnedByUserID = u.Id

WHERE e.EquipmentNumber = 'R-9001';