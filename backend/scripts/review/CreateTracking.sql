IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
CREATE TABLE [Trackers] (
    [Id] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [OwnerId] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    CONSTRAINT [PK_Trackers] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Trackers_Id] CHECK (LEN([Id]) > 0 AND DATALENGTH([Id]) = DATALENGTH(RTRIM([Id])) AND REPLACE([Id], N'-', N'_') NOT LIKE N'%[^A-Za-z0-9_]%'),
    CONSTRAINT [CK_Trackers_OwnerId] CHECK (LEN([OwnerId]) > 0)
);

CREATE TABLE [Positions] (
    [Id] bigint NOT NULL IDENTITY,
    [TrackerId] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Latitude] float NOT NULL,
    [Longitude] float NOT NULL,
    [Speed] float NULL,
    [RecordedAt] datetimeoffset(7) NOT NULL,
    [CreatedAt] datetimeoffset(7) NOT NULL DEFAULT (TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')),
    CONSTRAINT [PK_Positions] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Positions_CreatedAtUtc] CHECK (DATEPART(TZOFFSET, [CreatedAt]) = 0),
    CONSTRAINT [CK_Positions_Latitude] CHECK ([Latitude] BETWEEN -90 AND 90),
    CONSTRAINT [CK_Positions_Longitude] CHECK ([Longitude] BETWEEN -180 AND 180),
    CONSTRAINT [CK_Positions_RecordedAtUtc] CHECK (DATEPART(TZOFFSET, [RecordedAt]) = 0),
    CONSTRAINT [CK_Positions_Speed] CHECK ([Speed] >= 0),
    CONSTRAINT [CK_Positions_TrackerId] CHECK (LEN([TrackerId]) > 0 AND DATALENGTH([TrackerId]) = DATALENGTH(RTRIM([TrackerId])) AND REPLACE([TrackerId], N'-', N'_') NOT LIKE N'%[^A-Za-z0-9_]%'),
    CONSTRAINT [FK_Positions_Trackers_TrackerId] FOREIGN KEY ([TrackerId]) REFERENCES [Trackers] ([Id]) ON DELETE NO ACTION
);

CREATE UNIQUE INDEX [IX_Positions_TrackerId_RecordedAt] ON [Positions] ([TrackerId], [RecordedAt]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261216202326_CreateTracking', N'10.0.16');

COMMIT;
GO
