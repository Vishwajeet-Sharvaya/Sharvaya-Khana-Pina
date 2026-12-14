USE [SharvayaPetPooja]
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- ==================================================
-- Insert / Update : MenuItem
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[MenuItem_INS_UPD]
    @pkID BIGINT,
    @CategoryId INT,
    @Name NVARCHAR(150),
    @Description NVARCHAR(500) = NULL,
    @Price DECIMAL(18, 2),
    @TaxRate DECIMAL(5, 2) = 5.00,
    @ImageUrl NVARCHAR(500) = NULL,
    @IsVeg BIT = 1,
    @IsAvailable BIT = 1,
    @ShortCode NVARCHAR(30) = NULL,
    @LoginUserID NVARCHAR(50) = NULL,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        SET @ReturnCode = 0;
        SET @ReturnMsg = '';

        IF NOT EXISTS (SELECT 1 FROM dbo.MST_MenuItem WHERE ItemId = @pkID)
        BEGIN
            INSERT INTO dbo.MST_MenuItem (CategoryId, Name, Description, Price, TaxRate, ImageUrl, IsVeg, IsAvailable, ShortCode)
            VALUES (@CategoryId, @Name, @Description, @Price, @TaxRate, @ImageUrl, @IsVeg, @IsAvailable, @ShortCode);

            SET @ReturnCode = 1;
            SET @ReturnMsg = 'Menu Item Added Successfully !';
        END
        ELSE
        BEGIN
            UPDATE dbo.MST_MenuItem
            SET CategoryId = @CategoryId,
                Name = @Name,
                Description = @Description,
                Price = @Price,
                TaxRate = @TaxRate,
                ImageUrl = @ImageUrl,
                IsVeg = @IsVeg,
                IsAvailable = @IsAvailable,
                ShortCode = @ShortCode
            WHERE ItemId = @pkID;

            SET @ReturnCode = 2;
            SET @ReturnMsg = 'Menu Item Updated Successfully !';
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
-- List / Search / Paginate : MenuItem
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[MenuItemList]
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
    FROM dbo.MST_MenuItem m
    INNER JOIN dbo.MST_Category c ON m.CategoryId = c.CategoryId
    WHERE c.OutletId = @OutletId;

    IF (@SearchKey IS NOT NULL AND LTRIM(RTRIM(@SearchKey)) <> '')
    BEGIN
        SELECT m.ItemId AS pkID, m.CategoryId, c.Name AS CategoryName, m.Name, m.Description, m.Price, m.TaxRate, m.IsVeg, m.IsAvailable, m.ShortCode
        FROM dbo.MST_MenuItem m
        INNER JOIN dbo.MST_Category c ON m.CategoryId = c.CategoryId
        WHERE c.OutletId = @OutletId
          AND CONCAT(ISNULL(m.Name, ''), ' ', ISNULL(c.Name, ''), ' ', ISNULL(m.ShortCode, '')) LIKE CONCAT('%', @SearchKey, '%')
        ORDER BY m.Name ASC;
        RETURN;
    END

    IF (@pkID = 0 OR @pkID IS NULL)
    BEGIN
        SELECT m.ItemId AS pkID, m.CategoryId, c.Name AS CategoryName, m.Name, m.Description, m.Price, m.TaxRate, m.IsVeg, m.IsAvailable, m.ShortCode
        FROM dbo.MST_MenuItem m
        INNER JOIN dbo.MST_Category c ON m.CategoryId = c.CategoryId
        WHERE c.OutletId = @OutletId
        ORDER BY m.ItemId DESC
        OFFSET @StartNo - 1 ROWS
        FETCH NEXT @PageSize ROWS ONLY;
    END
    ELSE
    BEGIN
        SELECT m.ItemId AS pkID, m.CategoryId, c.Name AS CategoryName, m.Name, m.Description, m.Price, m.TaxRate, m.IsVeg, m.IsAvailable, m.ShortCode
        FROM dbo.MST_MenuItem m
        INNER JOIN dbo.MST_Category c ON m.CategoryId = c.CategoryId
        WHERE m.ItemId = @pkID AND c.OutletId = @OutletId;
    END
END
GO

-- ==================================================
-- Delete : MenuItem
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[MenuItem_DEL]
    @pkID BIGINT,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        DELETE FROM dbo.MST_MenuItem WHERE ItemId = @pkID;
        SET @ReturnCode = 1;
        SET @ReturnMsg = 'Menu Item Deleted Successfully';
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
