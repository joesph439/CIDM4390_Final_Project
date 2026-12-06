SELECT
    sr.RentalNumber,
    sra.SmallRentalAssignmentID,
    sra.ProjectID,
    sra.CrewType,
    sra.AssignedDate,
    sra.RemovedDate
FROM SmallRental sr
LEFT JOIN SmallRentalAssignment sra
    ON sr.SmallRentalID = sra.SmallRentalID
    AND sra.RemovedDate IS NULL
WHERE sr.RentalNumber = 'SR-1001';