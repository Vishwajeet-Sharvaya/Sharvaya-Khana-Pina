USE [SharvayaPetPooja]
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- ==================================================
-- List / Search / Paginate : Orders (Company + Outlet + FinYear Scoped)
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[OrderList]
    @pkID BIGINT = 0,
    @CompanyId INT = 1,
    @OutletId INT = 1,
    @FinYear NVARCHAR(20) = NULL,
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
    FROM dbo.Orders
    WHERE CompanyId = @CompanyId
      AND OutletId = @OutletId
      AND (@FinYear IS NULL OR @FinYear = '' OR FinYear = @FinYear);

    IF (@SearchKey IS NOT NULL AND LTRIM(RTRIM(@SearchKey)) <> '')
    BEGIN
        SELECT o.OrderId AS pkID, o.CompanyId, o.OutletId, o.FinYear, o.OrderNumber, o.OrderType, o.Status,
               o.SubTotal, o.TaxAmount, o.DiscountAmount, o.TotalAmount, o.PaymentMode,
               o.CustomerName, o.CustomerPhone, o.CreatedAt, o.ClosedAt
        FROM dbo.Orders o
        WHERE o.CompanyId = @CompanyId
          AND o.OutletId = @OutletId
          AND (@FinYear IS NULL OR @FinYear = '' OR o.FinYear = @FinYear)
          AND CONCAT(ISNULL(o.OrderNumber, ''), ' ', ISNULL(o.CustomerName, ''), ' ', ISNULL(o.CustomerPhone, ''), ' ', ISNULL(o.Status, '')) LIKE CONCAT('%', @SearchKey, '%')
        ORDER BY o.CreatedAt DESC;
        RETURN;
    END

    IF (@pkID = 0 OR @pkID IS NULL)
    BEGIN
        SELECT o.OrderId AS pkID, o.CompanyId, o.OutletId, o.FinYear, o.OrderNumber, o.OrderType, o.Status,
               o.SubTotal, o.TaxAmount, o.DiscountAmount, o.TotalAmount, o.PaymentMode,
               o.CustomerName, o.CustomerPhone, o.CreatedAt, o.ClosedAt
        FROM dbo.Orders o
        WHERE o.CompanyId = @CompanyId
          AND o.OutletId = @OutletId
          AND (@FinYear IS NULL OR @FinYear = '' OR o.FinYear = @FinYear)
        ORDER BY o.CreatedAt DESC
        OFFSET @StartNo - 1 ROWS
        FETCH NEXT @PageSize ROWS ONLY;
    END
    ELSE
    BEGIN
        SELECT o.OrderId AS pkID, o.CompanyId, o.OutletId, o.FinYear, o.OrderNumber, o.OrderType, o.Status,
               o.SubTotal, o.TaxAmount, o.DiscountAmount, o.TotalAmount, o.PaymentMode,
               o.CustomerName, o.CustomerPhone, o.CreatedAt, o.ClosedAt
        FROM dbo.Orders o
        WHERE o.OrderId = @pkID AND o.CompanyId = @CompanyId AND o.OutletId = @OutletId;
    END
END
GO

-- ==================================================
-- Delete / Cancel : Order (Company + Outlet Scoped)
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[Order_DEL]
    @pkID BIGINT,
    @CompanyId INT = 1,
    @OutletId INT = 1,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        UPDATE dbo.Orders
        SET Status = 'Cancelled'
        WHERE OrderId = @pkID AND CompanyId = @CompanyId AND OutletId = @OutletId;

        SET @ReturnCode = 1;
        SET @ReturnMsg = 'Order Cancelled Successfully';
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
