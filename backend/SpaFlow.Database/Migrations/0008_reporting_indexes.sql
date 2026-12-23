-- Every signed-in user asks for notifications twice a minute, so they must not read the whole audit trail.
CREATE INDEX IX_AuditLogs_Appointments ON dbo.AuditLogs (TenantId, Id DESC)
    INCLUDE (Action, EntityId, OccurredAtUtc) WHERE EntityType = 'Appointment';

-- Revenue sums are answered from the index alone.
DROP INDEX IX_Payments_Date ON dbo.Payments;
CREATE INDEX IX_Payments_Date ON dbo.Payments (TenantId, BusinessDate) INCLUDE (Method, Amount);
