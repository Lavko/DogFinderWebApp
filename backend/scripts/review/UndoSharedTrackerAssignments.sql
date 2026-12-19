BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM [Trackers] WHERE [LocalDeviceOwnerId] IS NULL)
    THROW 51002, 'A tracker has no legacy device binding. Rollback would lose data.', 1;

DROP TABLE [TrackerAssignments];

ALTER TABLE [Trackers] DROP CONSTRAINT [CK_Trackers_LocalDeviceOwnerId];

DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Trackers]') AND [c].[name] = N'LocalDeviceOwnerId');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [Trackers] DROP CONSTRAINT ' + @var + ';');
ALTER TABLE [Trackers] ALTER COLUMN [LocalDeviceOwnerId] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL;

EXEC sp_rename N'[Trackers].[LocalDeviceOwnerId]', N'OwnerId', 'COLUMN';

ALTER TABLE [Trackers] ADD CONSTRAINT [CK_Trackers_OwnerId] CHECK (LEN([OwnerId]) > 0);

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'20261219103138_SharedTrackerAssignments';

COMMIT;
GO
