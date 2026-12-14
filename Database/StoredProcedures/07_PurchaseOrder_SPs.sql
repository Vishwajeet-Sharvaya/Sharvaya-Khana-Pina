USE [SharvayaPetPooja]
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- ==================================================
-- List / Search / Paginate : PurchaseOrders (Company + Outlet + FinYear Scoped)
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[PurchaseOrderList]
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
    FROM dbo.PurchaseOrders
    WHERE CompanyId = @CompanyId
      AND OutletId = @OutletId
      AND (@FinYear IS NULL OR @FinYear = '' OR FinYear = @FinYear);

    IF (@SearchKey IS NOT NULL AND LTRIM(RTRIM(@SearchKey)) <> '')
    BEGIN
        SELECT po.POId AS pkID, po.CompanyId, po.OutletId, po.FinYear, po.InvoiceNumber, po.SupplierId, s.Name AS SupplierName,
               po.Status, po.PaymentStatus, po.PaymentMode, po.SubTotal, po.TaxAmount, po.TotalAmount, po.OrderDate, po.IsStockPosted
        FROM dbo.PurchaseOrders po
        LEFT JOIN dbo.MST_Supplier s ON po.SupplierId = s.SupplierId
        WHERE po.CompanyId = @CompanyId
          AND po.OutletId = @OutletId
          AND (@FinYear IS NULL OR @FinYear = '' OR po.FinYear = @FinYear)
          AND CONCAT(ISNULL(po.InvoiceNumber, ''), ' ', ISNULL(s.Name, ''), ' ', ISNULL(po.Status, '')) LIKE CONCAT('%', @SearchKey, '%')
        ORDER BY po.OrderDate DESC;
        RETURN;
    END

    IF (@pkID = 0 OR @pkID IS NULL)
    BEGIN
        SELECT po.POId AS pkID, po.CompanyId, po.OutletId, po.FinYear, po.InvoiceNumber, po.SupplierId, s.Name AS SupplierName,
               po.Status, po.PaymentStatus, po.PaymentMode, po.SubTotal, po.TaxAmount, po.TotalAmount, po.OrderDate, po.IsStockPosted
        FROM dbo.PurchaseOrders po
        LEFT JOIN dbo.MST_Supplier s ON po.SupplierId = s.SupplierId
        WHERE po.CompanyId = @CompanyId
          AND po.OutletId = @OutletId
          AND (@FinYear IS NULL OR @FinYear = '' OR po.FinYear = @FinYear)
        ORDER BY po.OrderDate DESC
        OFFSET @StartNo - 1 ROWS
        FETCH NEXT @PageSize ROWS ONLY;
    END
    ELSE
    BEGIN
        SELECT po.POId AS pkID, po.CompanyId, po.OutletId, po.FinYear, po.InvoiceNumber, po.SupplierId, s.Name AS SupplierName,
               po.Status, po.PaymentStatus, po.PaymentMode, po.SubTotal, po.TaxAmount, po.TotalAmount, po.OrderDate, po.IsStockPosted
        FROM dbo.PurchaseOrders po
        LEFT JOIN dbo.MST_Supplier s ON po.SupplierId = s.SupplierId
        WHERE po.POId = @pkID AND po.CompanyId = @CompanyId AND po.OutletId = @OutletId;
    END
END
GO

-- ==================================================
-- Delete : PurchaseOrder (Company + Outlet Scoped)
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[PurchaseOrder_DEL]
    @pkID BIGINT,
    @CompanyId INT = 1,
    @OutletId INT = 1,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        DELETE FROM dbo.PurchaseOrderItems WHERE POId = @pkID;
        DELETE FROM dbo.PurchaseOrders WHERE POId = @pkID AND CompanyId = @CompanyId AND OutletId = @OutletId;

        SET @ReturnCode = 1;
        SET @ReturnMsg = 'Purchase Order Deleted Successfully';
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
