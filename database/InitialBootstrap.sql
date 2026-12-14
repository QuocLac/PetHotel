-- Run only against the PetHotel database selected in SSMS/sqlcmd.
IF DB_NAME() <> N'PetHotel' THROW 50001, 'Select the PetHotel database before running this script.', 1;
SET XACT_ABORT ON;
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

IF DB_NAME() <> N'PetHotel' THROW 50001, 'Select the PetHotel database before running this script.', 1;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027115638_InitialBootstrap'
)
BEGIN
    CREATE TABLE [dbo].[BootstrapState] (
        [Id] int NOT NULL,
        [Version] nvarchar(32) NOT NULL,
        CONSTRAINT [PK_BootstrapState] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027115638_InitialBootstrap'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Version') AND [object_id] = OBJECT_ID(N'[dbo].[BootstrapState]'))
        SET IDENTITY_INSERT [dbo].[BootstrapState] ON;
    EXEC(N'INSERT INTO [dbo].[BootstrapState] ([Id], [Version])
    VALUES (1, N''OPS-01'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Version') AND [object_id] = OBJECT_ID(N'[dbo].[BootstrapState]'))
        SET IDENTITY_INSERT [dbo].[BootstrapState] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027115638_InitialBootstrap'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261027115638_InitialBootstrap', N'10.0.14');
END;

COMMIT;
GO

