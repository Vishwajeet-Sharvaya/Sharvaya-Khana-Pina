USE [SharvayaPetPooja]
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- Ensure Outlet-wise & Source/Reply columns exist on CustomerFeedback
IF COL_LENGTH('dbo.CustomerFeedback', 'CompanyId') IS NULL
    ALTER TABLE dbo.CustomerFeedback ADD CompanyId INT NOT NULL CONSTRAINT DF_CustomerFeedback_CompanyId DEFAULT 1;
IF COL_LENGTH('dbo.CustomerFeedback', 'OutletId') IS NULL
    ALTER TABLE dbo.CustomerFeedback ADD OutletId INT NOT NULL CONSTRAINT DF_CustomerFeedback_OutletId DEFAULT 1;
IF COL_LENGTH('dbo.CustomerFeedback', 'CustomerName') IS NULL
    ALTER TABLE dbo.CustomerFeedback ADD CustomerName NVARCHAR(150) NULL;
IF COL_LENGTH('dbo.CustomerFeedback', 'Source') IS NULL
    ALTER TABLE dbo.CustomerFeedback ADD Source NVARCHAR(30) NOT NULL CONSTRAINT DF_CustomerFeedback_Source DEFAULT 'Dine-In';
IF COL_LENGTH('dbo.CustomerFeedback', 'AdminReply') IS NULL
    ALTER TABLE dbo.CustomerFeedback ADD AdminReply NVARCHAR(500) NULL;
IF COL_LENGTH('dbo.CustomerFeedback', 'RepliedAt') IS NULL
    ALTER TABLE dbo.CustomerFeedback ADD RepliedAt DATETIME NULL;
GO

-- ==================================================
-- Insert / Update : CustomerReview (Outlet-wise Live Reviews & Admin Reply)
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[CustomerReview_INS_UPD]
    @pkID BIGINT = 0,
    @CompanyId INT = 1,
    @OutletId INT = 1,
    @CustomerId INT = NULL,
    @OrderId INT = NULL,
    @CustomerName NVARCHAR(150) = NULL,
    @Rating INT = 5,
    @Comment NVARCHAR(1000) = NULL,
    @Source NVARCHAR(30) = 'Dine-In',
    @AdminReply NVARCHAR(500) = NULL,
    @LoginUserID NVARCHAR(50) = NULL,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        SET @ReturnCode = 0;
        SET @ReturnMsg = '';

        IF NOT EXISTS (SELECT 1 FROM dbo.CustomerFeedback WHERE FeedbackId = @pkID AND OutletId = @OutletId)
        BEGIN
            INSERT INTO dbo.CustomerFeedback (CompanyId, OutletId, CustomerId, OrderId, CustomerName, Rating, Comment, Source, CreatedAt)
            VALUES (@CompanyId, @OutletId, @CustomerId, @OrderId, ISNULL(NULLIF(LTRIM(RTRIM(@CustomerName)), ''), 'Guest'), @Rating, @Comment, ISNULL(NULLIF(@Source, ''), 'Dine-In'), GETDATE());

            SET @ReturnCode = 1;
            SET @ReturnMsg = 'Customer Review Added Successfully !';
        END
        ELSE
        BEGIN
            UPDATE dbo.CustomerFeedback
            SET AdminReply = @AdminReply,
                RepliedAt = CASE WHEN @AdminReply IS NOT NULL AND LTRIM(RTRIM(@AdminReply)) <> '' THEN GETDATE() ELSE RepliedAt END
            WHERE FeedbackId = @pkID AND OutletId = @OutletId;

            SET @ReturnCode = 2;
            SET @ReturnMsg = 'Reply Saved Successfully !';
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
-- List / Search / Filter : CustomerReview (Outlet-wise)
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[CustomerReviewList]
    @pkID BIGINT = 0,
    @OutletId INT = 1,
    @Source NVARCHAR(30) = NULL,
    @Rating INT = NULL,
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
    FROM dbo.CustomerFeedback f
    WHERE f.OutletId = @OutletId
      AND (@Source IS NULL OR @Source = '' OR f.Source = @Source)
      AND (@Rating IS NULL OR @Rating = 0 OR (@Rating = 3 AND f.Rating <= 3) OR (@Rating > 3 AND f.Rating = @Rating));

    SELECT f.FeedbackId AS pkID,
           f.CompanyId,
           f.OutletId,
           ISNULL(o.OutletName, 'Main Outlet') AS OutletName,
           f.CustomerId,
           f.OrderId,
           ISNULL(NULLIF(f.CustomerName, ''), ISNULL(c.Name, 'Walk-in Guest')) AS CustomerName,
           f.Rating,
           ISNULL(f.Comment, '') AS Comment,
           ISNULL(f.Source, 'Dine-In') AS Source,
           f.AdminReply,
           f.RepliedAt,
           f.CreatedAt
    FROM dbo.CustomerFeedback f
    LEFT JOIN dbo.MST_Customer c ON f.CustomerId = c.CustomerId
    LEFT JOIN dbo.MST_Outlet o ON f.OutletId = o.OutletId
    WHERE f.OutletId = @OutletId
      AND (@pkID = 0 OR @pkID IS NULL OR f.FeedbackId = @pkID)
      AND (@Source IS NULL OR @Source = '' OR f.Source = @Source)
      AND (@Rating IS NULL OR @Rating = 0 OR (@Rating = 3 AND f.Rating <= 3) OR (@Rating > 3 AND f.Rating = @Rating))
      AND (@SearchKey IS NULL OR LTRIM(RTRIM(@SearchKey)) = '' OR CONCAT(ISNULL(f.CustomerName, ''), ' ', ISNULL(c.Name, ''), ' ', ISNULL(f.Comment, ''), ' ', ISNULL(f.Source, '')) LIKE CONCAT('%', @SearchKey, '%'))
    ORDER BY f.CreatedAt DESC
    OFFSET @StartNo - 1 ROWS
    FETCH NEXT @PageSize ROWS ONLY;
END
GO

-- ==================================================
-- Delete : CustomerReview
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[CustomerReview_DEL]
    @pkID BIGINT,
    @OutletId INT = 1,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        DELETE FROM dbo.CustomerFeedback WHERE FeedbackId = @pkID AND OutletId = @OutletId;
        SET @ReturnCode = 1;
        SET @ReturnMsg = 'Customer Review Deleted Successfully';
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
