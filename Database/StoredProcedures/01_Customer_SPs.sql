USE [SharvayaPetPooja]
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- ==================================================
-- Insert / Update : Customer
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[Customer_INS_UPD]
    @pkID BIGINT,
    @OutletId INT,
    @Name NVARCHAR(150),
    @Phone NVARCHAR(30),
    @Email NVARCHAR(150) = NULL,
    @DOB DATE = NULL,
    @Anniversary DATE = NULL,
    @LoginUserID NVARCHAR(50) = NULL,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        SET @ReturnCode = 0;
        SET @ReturnMsg = '';

        IF NOT EXISTS (SELECT 1 FROM dbo.MST_Customer WHERE CustomerId = @pkID AND OutletId = @OutletId)
        BEGIN
            INSERT INTO dbo.MST_Customer (OutletId, Name, Phone, Email, DOB, Anniversary, TotalVisits, TotalSpend, LoyaltyPoints, CreatedAt)
            VALUES (@OutletId, @Name, @Phone, @Email, @DOB, @Anniversary, 0, 0, 0, GETDATE());

            SET @ReturnCode = 1;
            SET @ReturnMsg = 'Customer Added Successfully !';
        END
        ELSE
        BEGIN
            UPDATE dbo.MST_Customer
            SET Name = @Name,
                Phone = @Phone,
                Email = @Email,
                DOB = @DOB,
                Anniversary = @Anniversary
            WHERE CustomerId = @pkID AND OutletId = @OutletId;

            SET @ReturnCode = 2;
            SET @ReturnMsg = 'Customer Updated Successfully !';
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
-- List / Search / Paginate : Customer
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[CustomerList]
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
    FROM dbo.MST_Customer
    WHERE OutletId = @OutletId;

    IF (@SearchKey IS NOT NULL AND LTRIM(RTRIM(@SearchKey)) <> '')
    BEGIN
        SELECT CustomerId AS pkID, OutletId, Name, Phone, Email, DOB, Anniversary, TotalVisits, TotalSpend, LoyaltyPoints, CreatedAt
        FROM dbo.MST_Customer
        WHERE OutletId = @OutletId
          AND CONCAT(ISNULL(Name, ''), ' ', ISNULL(Phone, ''), ' ', ISNULL(Email, '')) LIKE CONCAT('%', @SearchKey, '%')
        ORDER BY CreatedAt DESC;
        RETURN;
    END

    IF (@pkID = 0 OR @pkID IS NULL)
    BEGIN
        SELECT CustomerId AS pkID, OutletId, Name, Phone, Email, DOB, Anniversary, TotalVisits, TotalSpend, LoyaltyPoints, CreatedAt
        FROM dbo.MST_Customer
        WHERE OutletId = @OutletId
        ORDER BY CreatedAt DESC
        OFFSET @StartNo - 1 ROWS
        FETCH NEXT @PageSize ROWS ONLY;
    END
    ELSE
    BEGIN
        SELECT CustomerId AS pkID, OutletId, Name, Phone, Email, DOB, Anniversary, TotalVisits, TotalSpend, LoyaltyPoints, CreatedAt
        FROM dbo.MST_Customer
        WHERE CustomerId = @pkID AND OutletId = @OutletId;
    END
END
GO

-- ==================================================
-- Delete : Customer
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[Customer_DEL]
    @pkID BIGINT,
    @OutletId INT = 1,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        DELETE FROM dbo.MST_Customer WHERE CustomerId = @pkID AND OutletId = @OutletId;
        SET @ReturnCode = 1;
        SET @ReturnMsg = 'Customer Deleted Successfully';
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
