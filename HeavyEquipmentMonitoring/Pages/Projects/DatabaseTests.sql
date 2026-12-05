SELECT
    i.InspectionID,
    e.EquipmentNumber,
    i.SignedByName,
    i.Status,
    i.ReviewStatus,
    i.HasCriticalDefect,
    i.CompletedAt
FROM Inspection i
INNER JOIN Equipment e
    ON i.EquipmentID = e.EquipmentID
WHERE i.Status = 'Pending Review'
AND i.ReviewStatus = 'Pending'
ORDER BY i.InspectionID DESC;