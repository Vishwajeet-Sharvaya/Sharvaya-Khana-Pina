USE [SharvayaPetPooja]
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- ==================================================
-- Insert / Update : Supplier
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[Supplier_INS_UPD]
    @pkID BIGINT,
    @OutletId INT,
    @Name NVARCHAR(150),
    @Phone NVARCHAR(30) = NULL,
    @Email NVARCHAR(150) = NULL,
    @GSTNumber NVARCHAR(30) = NULL,
    @Address NVARCHAR(300) = NULL,
    @LoginUserID NVARCHAR(50) = NULL,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        SET @ReturnCode = 0;
        SET @ReturnMsg = '';

        IF NOT EXISTS (SELECT 1 FROM dbo.MST_Supplier WHERE SupplierId = @pkID AND OutletId = @OutletId)
        BEGIN
            INSERT INTO dbo.MST_Supplier (OutletId, Name, Phone, Email, GSTNumber, Address)
            VALUES (@OutletId, @Name, @Phone, @Email, @GSTNumber, @Address);

            SET @ReturnCode = 1;
            SET @ReturnMsg = 'Supplier Added Successfully !';
        END
        ELSE
        BEGIN
            UPDATE dbo.MST_Supplier
            SET Name = @Name,
                Phone = @Phone,
                Email = @Email,
                GSTNumber = @GSTNumber,
                Address = @Address
            WHERE SupplierId = @pkID AND OutletId = @OutletId;

            SET @ReturnCode = 2;
            SET @ReturnMsg = 'Supplier Updated Successfully !';
        END

        COMMIT TRANSACTION ChkPoint
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION ChkPoint;
        DECLARE @ErrorMessage NVARCHAR(4000) = ERROR_MESSAGE();
        DECLARE @ErrorSeverity INT = ERROR_SEVERITY();
        DECLARE @ErrorState INT = ERROR_STATE();
        RAISERROR (@ErrorMessage, @ErrorSeverity, @ErrorState);

        SET @ReturnCode = 0;
        SET @ReturnMsg = 'Some Error occurred';
    END CATCH

    SELECT @ReturnCode AS ReturnCode, @ReturnMsg AS ReturnMsg;
END
GO

-- ==================================================
-- List / Search / Paginate : Supplier
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[SupplierList]
    @pkID BIGINT = 0,
    @OutletId INT = 1,
    @LoginUserID NVARCHAR(50) = NULL,
    @SearchKey NVARCHAR(100) = NULL,
    @PageNo INT = 1,
    @PageSize INT = 50,
    @TotalCount INT = 0 OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    IF @PageNo <= 0 SET @PageNo = 1;
    IF @PageSize <= 0 SET @PageSize = 50;

    DECLARE @StartNo INT = (@PageNo * @PageSize) - (@PageSize - 1);

    SELECT @TotalCount = COUNT(1)
    FROM dbo.MST_Supplier
    WHERE OutletId = @OutletId;

    IF (@SearchKey IS NOT NULL AND LTRIM(RTRIM(@SearchKey)) <> '')
    BEGIN
        SELECT SupplierId AS pkID, OutletId, Name, Phone, Email, GSTNumber, Address
        FROM dbo.MST_Supplier
        WHERE OutletId = @OutletId
          AND CONCAT(ISNULL(Name, ''), ' ', ISNULL(Phone, ''), ' ', ISNULL(GSTNumber, '')) LIKE CONCAT('%', @SearchKey, '%')
        ORDER BY Name ASC;
        RETURN;
    END

    IF (@pkID = 0 OR @pkID IS NULL)
    BEGIN
        SELECT SupplierId AS pkID, OutletId, Name, Phone, Email, GSTNumber, Address
        FROM dbo.MST_Supplier
        WHERE OutletId = @OutletId
        ORDER BY SupplierId DESC
        OFFSET @StartNo - 1 ROWS
        FETCH NEXT @PageSize ROWS ONLY;
    END
    ELSE
    BEGIN
        SELECT SupplierId AS pkID, OutletId, Name, Phone, Email, GSTNumber, Address
        FROM dbo.MST_Supplier
        WHERE SupplierId = @pkID AND OutletId = @OutletId;
    END
END
GO

-- ==================================================
-- Delete : Supplier
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[Supplier_DEL]
    @pkID BIGINT,
    @OutletId INT = 1,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        DELETE FROM dbo.MST_Supplier WHERE SupplierId = @pkID AND OutletId = @OutletId;
        SET @ReturnCode = 1;
        SET @ReturnMsg = 'Supplier Deleted Successfully';
        COMMIT TRANSACTION ChkPoint
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION ChkPoint;
        DECLARE @ErrorMessage NVARCHAR(4000) = ERROR_MESSAGE();
        DECLARE @ErrorSeverity INT = ERROR_SEVERITY();
        DECLARE @ErrorState INT = ERROR_STATE();
        RAISERROR (@ErrorMessage, @ErrorSeverity, @ErrorState);

        SET @ReturnCode = 0;
        SET @ReturnMsg = 'Some Error occurred';
    END CATCH

    SELECT @ReturnCode AS ReturnCode, @ReturnMsg AS ReturnMsg;
END
GO
