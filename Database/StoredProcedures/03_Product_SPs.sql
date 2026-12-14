USE [SharvayaPetPooja]
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- ==================================================
-- Insert / Update : Product (Raw Material / Inventory)
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[Product_INS_UPD]
    @pkID BIGINT,
    @OutletId INT,
    @Name NVARCHAR(150),
    @Unit NVARCHAR(30),
    @CurrentStock DECIMAL(18, 3) = 0,
    @ReorderLevel DECIMAL(18, 3) = 0,
    @CostPerUnit DECIMAL(18, 2) = 0,
    @ProductCode NVARCHAR(50) = NULL,
    @Category NVARCHAR(100) = NULL,
    @HsnCode NVARCHAR(30) = NULL,
    @IsActive BIT = 1,
    @LoginUserID NVARCHAR(50) = NULL,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        SET @ReturnCode = 0;
        SET @ReturnMsg = '';

        IF NOT EXISTS (SELECT 1 FROM dbo.MST_Product WHERE MaterialId = @pkID AND OutletId = @OutletId)
        BEGIN
            INSERT INTO dbo.MST_Product (OutletId, Name, Unit, CurrentStock, ReorderLevel, CostPerUnit, ProductCode, Category, HsnCode, IsActive)
            VALUES (@OutletId, @Name, @Unit, @CurrentStock, @ReorderLevel, @CostPerUnit, @ProductCode, @Category, @HsnCode, @IsActive);

            SET @ReturnCode = 1;
            SET @ReturnMsg = 'Product Added Successfully !';
        END
        ELSE
        BEGIN
            UPDATE dbo.MST_Product
            SET Name = @Name,
                Unit = @Unit,
                CurrentStock = @CurrentStock,
                ReorderLevel = @ReorderLevel,
                CostPerUnit = @CostPerUnit,
                ProductCode = @ProductCode,
                Category = @Category,
                HsnCode = @HsnCode,
                IsActive = @IsActive
            WHERE MaterialId = @pkID AND OutletId = @OutletId;

            SET @ReturnCode = 2;
            SET @ReturnMsg = 'Product Updated Successfully !';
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
-- List / Search / Paginate : Product
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[ProductList]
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
    FROM dbo.MST_Product
    WHERE OutletId = @OutletId;

    IF (@SearchKey IS NOT NULL AND LTRIM(RTRIM(@SearchKey)) <> '')
    BEGIN
        SELECT MaterialId AS pkID, OutletId, Name, Unit, CurrentStock, ReorderLevel, CostPerUnit, ProductCode, Category, HsnCode, IsActive
        FROM dbo.MST_Product
        WHERE OutletId = @OutletId
          AND CONCAT(ISNULL(Name, ''), ' ', ISNULL(ProductCode, ''), ' ', ISNULL(Category, '')) LIKE CONCAT('%', @SearchKey, '%')
        ORDER BY Name ASC;
        RETURN;
    END

    IF (@pkID = 0 OR @pkID IS NULL)
    BEGIN
        SELECT MaterialId AS pkID, OutletId, Name, Unit, CurrentStock, ReorderLevel, CostPerUnit, ProductCode, Category, HsnCode, IsActive
        FROM dbo.MST_Product
        WHERE OutletId = @OutletId
        ORDER BY MaterialId DESC
        OFFSET @StartNo - 1 ROWS
        FETCH NEXT @PageSize ROWS ONLY;
    END
    ELSE
    BEGIN
        SELECT MaterialId AS pkID, OutletId, Name, Unit, CurrentStock, ReorderLevel, CostPerUnit, ProductCode, Category, HsnCode, IsActive
        FROM dbo.MST_Product
        WHERE MaterialId = @pkID AND OutletId = @OutletId;
    END
END
GO

-- ==================================================
-- Delete : Product
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[Product_DEL]
    @pkID BIGINT,
    @OutletId INT = 1,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        DELETE FROM dbo.MST_Product WHERE MaterialId = @pkID AND OutletId = @OutletId;
        SET @ReturnCode = 1;
        SET @ReturnMsg = 'Product Deleted Successfully';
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
