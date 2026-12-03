SELECT
    MaintenanceID,
    EquipmentID,
    Status,
    CreatedAt,
    StartedAt,
    ServiceDate,
    CancelledAt,
    ServiceCost,
    TotalEngineHours,
    CompletedByUserID

FROM Maintenance

WHERE

    Status IS NULL

    OR Status NOT IN (
        'Scheduled',
        'In Progress',
        'Completed',
        'Cancelled'
    )

    OR CreatedAt IS NULL

    OR (
        Status = 'Scheduled'
        AND StartedAt IS NOT NULL
    )

    OR (
        Status IN ('In Progress', 'Completed')
        AND StartedAt IS NULL
    )

    OR (
        Status = 'Completed'
        AND (
            ServiceDate IS NULL
            OR ServiceCost IS NULL
            OR TotalEngineHours IS NULL
            OR CompletedByUserID IS NULL
            OR CAST(ServiceCost AS REAL) < 0
            OR TotalEngineHours < 0
        )
    )

    OR (
        Status = 'Cancelled'
        AND CancelledAt IS NULL
    )

    OR (
        Status != 'Completed'
        AND (
            ServiceDate IS NOT NULL
            OR ServiceCost IS NOT NULL
            OR TotalEngineHours IS NOT NULL
            OR CompletedByUserID IS NOT NULL
        )
    )

    OR (
        Status != 'Cancelled'
        AND CancelledAt IS NOT NULL
    )

    OR StartedAt < CreatedAt

    OR ServiceDate < StartedAt

    OR CancelledAt < CreatedAt

    OR CancelledAt < StartedAt;
