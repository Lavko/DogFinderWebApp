BEGIN TRANSACTION;
DROP TABLE [Positions];

DROP TABLE [Trackers];

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'20261216202326_CreateTracking';

COMMIT;
GO
