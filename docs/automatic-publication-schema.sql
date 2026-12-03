-- Role: Owner-reviewed additive automatic-publication intent schema; run only after sql-demo-schema.sql and verified backup.
-- Assumed single demo business. No existing products are enrolled, changed or published by this script.
-- Agent preparation only: never executed by the implementation agent. Existing incompatible shapes fail without repair.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.AiPublicationProducts',N'U') IS NULL OR OBJECT_ID(N'dbo.AiKnowledgeAudit',N'U') IS NULL OR OBJECT_ID(N'dbo.ItemImageAsset',N'U') IS NULL
    THROW 51000, 'Review and apply the base demo schema first.', 1;
IF OBJECT_ID(N'dbo.AiProductPublicationIntents',N'U') IS NULL
    EXEC(N'CREATE TABLE dbo.AiProductPublicationIntents (
        ItemId int NOT NULL CONSTRAINT PK_AiProductPublicationIntents PRIMARY KEY,
        BusinessId nvarchar(40) NOT NULL,
        Enabled bit NOT NULL,
        AuthorId nvarchar(450) NOT NULL,
        Generation bigint NOT NULL CONSTRAINT CK_AiProductPublicationIntents_Generation CHECK (Generation > 0),
        UpdatedAt datetimeoffset NOT NULL
    );');
IF (SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.AiProductPublicationIntents') AND
    ((name=N'ItemId' AND TYPE_NAME(system_type_id)=N'int' AND is_identity=0) OR
     (name=N'BusinessId' AND TYPE_NAME(system_type_id)=N'nvarchar' AND max_length=80) OR
     (name=N'Enabled' AND TYPE_NAME(system_type_id)=N'bit') OR
     (name=N'AuthorId' AND TYPE_NAME(system_type_id)=N'nvarchar' AND max_length=900) OR
     (name=N'Generation' AND TYPE_NAME(system_type_id)=N'bigint') OR
     (name=N'UpdatedAt' AND TYPE_NAME(system_type_id)=N'datetimeoffset')) AND is_nullable=0) <> 6
    THROW 51000, 'Incompatible automatic publication intent schema. Review manually.', 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
    JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
    WHERE i.object_id=OBJECT_ID(N'dbo.AiProductPublicationIntents') AND i.is_primary_key=1 AND c.name=N'ItemId' AND ic.key_ordinal=1)
    THROW 51000, 'Automatic publication requires the ItemId primary key.', 1;
IF (SELECT COUNT(*) FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
    WHERE i.object_id=OBJECT_ID(N'dbo.AiProductPublicationIntents') AND i.is_primary_key=1 AND ic.key_ordinal>0) <> 1
    THROW 51000, 'Automatic publication requires a single-column primary key.', 1;
COMMIT TRANSACTION;
