-- The newest notification each user has seen.
ALTER TABLE dbo.Users ADD LastSeenNotificationId BIGINT NOT NULL CONSTRAINT DF_Users_Seen DEFAULT (0);
