BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM [AspNetUserLogins] WHERE RIGHT([ProviderKey], 1) <> N'|')
    THROW 51000, 'Invalid encoded provider key.', 1;
IF EXISTS (
    SELECT 1 FROM [AspNetUserLogins]
    GROUP BY [LoginProvider], LEFT([ProviderKey], DATALENGTH([ProviderKey]) / 2 - 1) COLLATE DATABASE_DEFAULT
    HAVING COUNT(*) > 1)
    THROW 51001, 'Provider identities conflict under the previous collation.', 1;

ALTER TABLE [AspNetUserLogins] DROP CONSTRAINT [PK_AspNetUserLogins];

UPDATE [AspNetUserLogins]
SET [ProviderKey] = LEFT([ProviderKey], DATALENGTH([ProviderKey]) / 2 - 1);

DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AspNetUserLogins]') AND [c].[name] = N'ProviderKey');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [AspNetUserLogins] DROP CONSTRAINT ' + @var + ';');
ALTER TABLE [AspNetUserLogins] ALTER COLUMN [ProviderKey] nvarchar(255) NOT NULL;

ALTER TABLE [AspNetUserLogins] ADD CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]);

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'20261218220133_ExactProviderIdentity';

COMMIT;
GO
