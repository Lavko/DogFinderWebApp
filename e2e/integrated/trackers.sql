-- The authorized owner needs a known tracker without history.
INSERT INTO dbo.Trackers (Id, LocalDeviceOwnerId) VALUES (N'TRK-EMPTY', N'local-owner-1');

-- SQL Server pads strings in comparisons. A distinct historical label must stay unmapped.
INSERT INTO dbo.Trackers (Id, LocalDeviceOwnerId) VALUES (N'TRK-UNMAPPED', N'local-owner-1 ');

-- Give the second owner real history to distinguish isolation from an empty result.
INSERT INTO dbo.Positions (TrackerId, Latitude, Longitude, RecordedAt)
VALUES (N'TRK-002', 52.471928, 20.549271, '2026-01-15T10:27:00.7654321+00:00');
