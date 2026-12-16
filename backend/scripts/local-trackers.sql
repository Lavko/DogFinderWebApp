-- Run manually against the local Compose database only.
IF DB_NAME() <> N'DogFinder'
    THROW 50000, 'Select the local DogFinder database.', 1;

INSERT INTO dbo.Trackers (Id, OwnerId)
SELECT fixture.Id, fixture.OwnerId
FROM (VALUES (N'TRK-001', N'local-owner-1'), (N'TRK-002', N'local-owner-2')) AS fixture(Id, OwnerId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Trackers AS t WHERE t.Id = fixture.Id);
