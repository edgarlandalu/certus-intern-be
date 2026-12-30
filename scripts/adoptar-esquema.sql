/*
Prepara una base creada con Alembic para que EF Core controle su esquema. Se ejecuta una sola vez por base, después de un
respaldo y con la cuenta que migra. No toca datos: da a restricciones e índices los nombres de la migración inicial, que
Alembic dejó al azar, y la registra como aplicada. Desde entonces, no vuelvas a usar Alembic para cambiar esta base.
*/
SET NOCOUNT, XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID('dbo.__EFMigrationsHistory') IS NOT NULL
    THROW 50001, N'Esta base ya la controla EF Core; no se cambió nada', 1;
IF OBJECT_ID('dbo.alembic_version') IS NULL
    THROW 50002, N'Esta base no la creó Alembic: usa el comando migrar', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.alembic_version WHERE version_num = 'c8f1a6d3e927')
    THROW 50003, N'La base no está en la última versión de Alembic (c8f1a6d3e927): ejecuta antes alembic upgrade head', 1;

BEGIN TRANSACTION;

DECLARE @cambios nvarchar(max) = N'';

-- Las restricciones únicas pasan a ser índices únicos, que es como EF los crea y los borra.
SELECT @cambios += N'ALTER TABLE dbo.' + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(k.name) + N';'
    + N'CREATE UNIQUE INDEX '
    + QUOTENAME(CASE k.is_system_named WHEN 1 THEN N'uq_' + t.name + N'_' + c.nombres ELSE k.name END)
    + N' ON dbo.' + QUOTENAME(t.name) + N' (' + c.columnas + N');'
FROM sys.key_constraints k
JOIN sys.tables t ON t.object_id = k.parent_object_id
CROSS APPLY (
    SELECT STRING_AGG(col.name, N'_') WITHIN GROUP (ORDER BY ic.key_ordinal) AS nombres,
        STRING_AGG(QUOTENAME(col.name), N', ') WITHIN GROUP (ORDER BY ic.key_ordinal) AS columnas
    FROM sys.index_columns ic
    JOIN sys.columns col ON col.object_id = ic.object_id AND col.column_id = ic.column_id
    WHERE ic.object_id = k.parent_object_id AND ic.index_id = k.unique_index_id
) c
WHERE k.type = 'UQ';

SELECT @cambios += N'EXEC sp_rename N''dbo.' + QUOTENAME(k.name) + N''', N''PK_' + t.name + N''', ''OBJECT'';'
FROM sys.key_constraints k
JOIN sys.tables t ON t.object_id = k.parent_object_id
WHERE k.type = 'PK' AND t.name <> 'alembic_version';

SELECT @cambios += N'EXEC sp_rename N''dbo.' + QUOTENAME(f.name) + N''', N''FK_' + OBJECT_NAME(f.parent_object_id) + N'_'
    + OBJECT_NAME(f.referenced_object_id) + N'_' + COL_NAME(c.parent_object_id, c.parent_column_id) + N''', ''OBJECT'';'
FROM sys.foreign_keys f
JOIN sys.foreign_key_columns c ON c.constraint_object_id = f.object_id;

EXEC sp_executesql @cambios;

CREATE TABLE dbo.__EFMigrationsHistory (
    MigrationId nvarchar(150) NOT NULL CONSTRAINT PK___EFMigrationsHistory PRIMARY KEY,
    ProductVersion nvarchar(32) NOT NULL
);
INSERT dbo.__EFMigrationsHistory VALUES (N'20261230220020_Inicial', N'10.0.16');

COMMIT;
PRINT N'Listo: desde ahora, el esquema se cambia con el comando migrar';
