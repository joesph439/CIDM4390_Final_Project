SELECT
    ProjectID,
    ProjectName,
    ProjectStatus,
    StartDate,
    EndDate
FROM Project
WHERE ProjectStatus = 'Completed'
AND (
    EndDate IS NULL
    OR EndDate < StartDate
);