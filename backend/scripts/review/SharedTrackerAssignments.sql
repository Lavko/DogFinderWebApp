BEGIN TRANSACTION;
ALTER TABLE [Trackers] DROP CONSTRAINT [CK_Trackers_OwnerId];

EXEC sp_rename N'[Trackers].[OwnerId]', N'LocalDeviceOwnerId', 'COLUMN';

DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Trackers]') AND [c].[name] = N'LocalDeviceOwnerId');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [Trackers] DROP CONSTRAINT ' + @var + ';');
ALTER TABLE [Trackers] ALTER COLUMN [LocalDeviceOwnerId] nvarchar(100) COLLATE Latin1_General_100_BIN2 NULL;

CREATE TABLE [TrackerAssignments] (
    [UserId] uniqueidentifier NOT NULL,
    [TrackerId] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    CONSTRAINT [PK_TrackerAssignments] PRIMARY KEY ([UserId], [TrackerId]),
    CONSTRAINT [CK_TrackerAssignments_TrackerId] CHECK (LEN([TrackerId]) > 0 AND DATALENGTH([TrackerId]) = DATALENGTH(RTRIM([TrackerId])) AND REPLACE([TrackerId], N'-', N'_') NOT LIKE N'%[^A-Za-z0-9_]%'),
    CONSTRAINT [FK_TrackerAssignments_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_TrackerAssignments_Trackers_TrackerId] FOREIGN KEY ([TrackerId]) REFERENCES [Trackers] ([Id]) ON DELETE CASCADE
);

ALTER TABLE [Trackers] ADD CONSTRAINT [CK_Trackers_LocalDeviceOwnerId] CHECK (LEN([LocalDeviceOwnerId]) > 0);

CREATE INDEX [IX_TrackerAssignments_TrackerId] ON [TrackerAssignments] ([TrackerId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261219103138_SharedTrackerAssignments', N'10.0.16');

COMMIT;
GO
