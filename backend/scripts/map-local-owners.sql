-- Local synthetic fixtures only. Pass stable account IDs with sqlcmd -v.
-- An empty variable leaves that legacy owner unmapped.
SET XACT_ABORT ON;
IF DB_NAME() <> N'DogFinder'
    THROW 50000, 'Select the local DogFinder database.', 1;

DECLARE @first nvarchar(4000) = NULLIF(N'$(Owner1UserId)', N'');
DECLARE @second nvarchar(4000) = NULLIF(N'$(Owner2UserId)', N'');
DECLARE @mapping TABLE (LocalDeviceOwnerId nvarchar(100) COLLATE Latin1_General_100_BIN2,
    UserId uniqueidentifier);

IF (@first IS NOT NULL AND (LEN(@first) <> 36 OR TRY_CONVERT(uniqueidentifier, @first) IS NULL))
    OR (@second IS NOT NULL AND (LEN(@second) <> 36 OR TRY_CONVERT(uniqueidentifier, @second) IS NULL))
    THROW 50001, 'Provide a complete stable account GUID for each mapped owner.', 1;

IF @first IS NOT NULL INSERT INTO @mapping VALUES (N'local-owner-1', CONVERT(uniqueidentifier, @first));
IF @second IS NOT NULL INSERT INTO @mapping VALUES (N'local-owner-2', CONVERT(uniqueidentifier, @second));

BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM @mapping m WHERE NOT EXISTS (SELECT 1 FROM dbo.AspNetUsers u WHERE u.Id = m.UserId))
    THROW 50002, 'A mapped account does not exist.', 1;

INSERT INTO dbo.TrackerAssignments (UserId, TrackerId)
SELECT m.UserId, t.Id
FROM @mapping m
JOIN dbo.Trackers t ON t.LocalDeviceOwnerId = m.LocalDeviceOwnerId
    AND DATALENGTH(t.LocalDeviceOwnerId) = DATALENGTH(m.LocalDeviceOwnerId)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.TrackerAssignments a WITH (UPDLOCK, HOLDLOCK)
    WHERE a.UserId = m.UserId AND a.TrackerId = t.Id);

COMMIT;
